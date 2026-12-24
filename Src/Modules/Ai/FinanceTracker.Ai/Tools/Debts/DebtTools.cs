using System.ComponentModel;
using FinanceTracker.Contracts.Debts;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Validation;
using FinanceTracker.Infrastructure.Common.Accounts;

namespace FinanceTracker.Ai.Tools.Debts;

/// <summary>
/// Tools for the user's debts.
/// </summary>
/// <param name="debtsService">Reads the debts, the same as the debts page.</param>
/// <param name="accountReader">Reads the accounts, as a card is often taken for a debt.</param>
/// <param name="timeProvider">The clock, whose time zone the days are in.</param>
/// <param name="pageLinks">Makes the links to the pages its results can be checked on.</param>
public sealed class DebtTools(IDebtsService debtsService, IAccountReader accountReader, TimeProvider timeProvider,
    PageLinks pageLinks)
{
    /// <summary>
    /// How many of a debt's payments a result holds at most.
    /// </summary>
    public const int MostPayments = 20;

    /// <summary>
    /// How many of the days a debt's history has a result holds at most.
    /// </summary>
    public const int MostMonths = 24;

    /// <summary>
    /// The user's debts, with more about one of them when it's named.
    /// </summary>
    /// <param name="name">The debt to give more about.</param>
    /// <param name="monthlyPayment">Another amount to pay a month.</param>
    /// <param name="oneOffPayment">A lump sum to pay off today.</param>
    /// <param name="planExtra">An extra a month to plan paying off all of them with, 0 for the saved plan.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>The debts, or a <see cref="ToolRefusal"/> for one the user doesn't have.</returns>
    [AiTool("get_debts")]
    [Description("Lists the debts the user is paying off, such as loans: what's owed, the interest rate, the " +
        "monthly payment and whether each is on track to be paid off. Given a debt's name it also has its payments, " +
        "its history, and when paying another amount a month, a lump sum today, or both would pay it off. A mortgage " +
        "has when its deal ends. For a bank card's balance and limit use list_accounts.")]
    public async Task<object> GetDebtsAsync(
        [Description("A debt's name, for more about it. Leave out for just the list.")] string? name = null,
        [Description("Another amount to pay towards the named debt a month, such as 300, to see when that would pay " +
            "it off. Needs name.")]
        decimal? monthlyPayment = null,
        [Description("A lump sum to pay off the named debt today, such as 10000, to see when that would pay it off " +
            "and the interest saved. Uses the debt's own monthly payment unless monthlyPayment is given. Needs name.")]
        decimal? oneOffPayment = null,
        [Description("Adds a plan for paying off all of them with this extra a month. 0 for the saved plan.")]
        decimal? planExtra = null,
        CancellationToken cancellationToken = default)
    {
        List<Debt> debts = [];

        await foreach (Debt debt in debtsService.GetDebtsAsync(cancellationToken))
        {
            debts.Add(debt);
        }

        bool isNamed = !string.IsNullOrWhiteSpace(name);

        if (monthlyPayment is <= 0 || (monthlyPayment is not null && !isNamed))
        {
            return new ToolRefusal("monthlyPayment has to be more than 0 and needs a debt's name, so nothing was " +
                                   "looked up. Call again with both.")
            {
                Names = debts.ConvertAll(static x => x.Name)
            };
        }

        if (oneOffPayment is <= 0 || (oneOffPayment is not null && !isNamed))
        {
            return new ToolRefusal("oneOffPayment has to be more than 0 and needs a debt's name, so nothing was " +
                                   "looked up. Call again with both.")
            {
                Names = debts.ConvertAll(static x => x.Name)
            };
        }

        if (planExtra is < 0 or > DebtPayoffSettingsValidator.MostExtra)
        {
            return new ToolRefusal("planExtra goes from 0 to a million a month, so nothing was looked up. Call " +
                                   "again with an amount in that range.")
            {
                Names = debts.ConvertAll(static x => x.Name)
            };
        }

        DebtDetails? details = null;

        if (isNamed)
        {
            if (NameMatch.Find(debts, name!, static x => x.Name) is not { } named)
            {
                return await RefuseAsync(name!, debts, cancellationToken);
            }

            if (oneOffPayment is not null && monthlyPayment is null && named.MonthlyPayment <= 0)
            {
                return new ToolRefusal($"{named.Name} has no monthly payment to go on after the lump sum, so nothing " +
                                       "was looked up. Call again with monthlyPayment too.")
                {
                    Names = debts.ConvertAll(static x => x.Name)
                };
            }

            details = await DetailsAsync(named, monthlyPayment, oneOffPayment, cancellationToken);
        }

        return new DebtList(debts.ConvertAll(ToSummary), debts.Sum(static x => x.Owed), pageLinks.For(ToolLinks.Debts))
        {
            Note = NoteFor(debts, details),
            Details = details,
            Plan = await PlanAsync(planExtra, cancellationToken)
        };
    }

    /// <summary>
    /// The plan for paying off all the debts, the saved one, or with <paramref name="extra"/> tried on it. Null when
    /// none was asked for.
    /// </summary>
    /// <param name="extra">The extra a month to try, 0 for the saved plan, null for no plan.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<DebtPlan?> PlanAsync(decimal? extra, CancellationToken cancellationToken)
    {
        if (extra is not { } tried)
        {
            return null;
        }

        DebtPayoffPlan plan = await debtsService.GetPayoffPlanAsync(null, cancellationToken);
        bool isSaved = tried == 0 || tried == plan.Settings.Extra;

        if (!isSaved)
        {
            DebtPayoffSettings tryOut = new()
            {
                Strategy = plan.Settings.Strategy,
                Extra = tried,
                IncludeMortgages = plan.Settings.IncludeMortgages
            };

            plan = await debtsService.GetPayoffPlanAsync(tryOut, cancellationToken);
        }

        DebtPayoffOutcome chosen = plan.Chosen;

        List<DebtPlanStep> order = chosen.Debts
            .Select(static x => new DebtPlanStep(x.Name, x.Forecast.PaidOffOn, x.ThisMonth))
            .ToList();

        return new DebtPlan(plan.Settings.Extra, WayName(plan.Settings.Strategy), ToWay(plan.Avalanche),
            ToWay(plan.Snowball), ToWay(plan.AsTheyAre), order)
        {
            ExtraGoesTo = chosen.Debts.Find(x => x.DebtId == chosen.ExtraGoesTo)?.Name,
            MortgagesLeftOut = plan.MortgagesLeftOut,
            IsSaved = isSaved
        };
    }

    /// <summary>
    /// What a model sees of one way of paying.
    /// </summary>
    /// <param name="outcome">The way of paying.</param>
    private static DebtPlanWay ToWay(DebtPayoffOutcome outcome) =>
        new(outcome.DebtFreeOn, outcome.Months, outcome.Interest);

    /// <summary>
    /// e.g. <c>highest rate first</c>.
    /// </summary>
    /// <param name="strategy">The strategy.</param>
    private static string WayName(PayoffStrategy strategy)
    {
        if (strategy == PayoffStrategy.Snowball)
        {
            return "smallest balance first";
        }

        return "highest rate first";
    }

    /// <summary>
    /// Says no debt has a name, or that it's an account's.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="debts">The debts.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<ToolRefusal> RefuseAsync(string name, List<Debt> debts, CancellationToken cancellationToken)
    {
        ToolRefusal refusal = NameMatch.Refuse("debt", name, debts.Select(static x => x.Name));
        List<AccountInfo> accounts = await accountReader.GetAccountsAsync(cancellationToken);

        if (NameMatch.Find(accounts, name, static x => x.Name) is not { } account)
        {
            return refusal;
        }

        return refusal with
        {
            Problem = $"{account.Name} is an account or card rather than a debt, so nothing was looked up. Call " +
                      "list_accounts for its balance and limit."
        };
    }

    /// <summary>
    /// What to say about the debts, null for nothing.
    /// </summary>
    /// <param name="debts">The debts.</param>
    /// <param name="details">More about one of them, null for none.</param>
    private static string? NoteFor(List<Debt> debts, DebtDetails? details)
    {
        if (debts.Count == 0)
        {
            return ToolText.NoneKept("debts");
        }

        return details is null ? null : ToolText.FromBanks;
    }

    /// <summary>
    /// What a model sees of a debt.
    /// </summary>
    /// <param name="debt">The debt.</param>
    private static DebtSummary ToSummary(Debt debt) => new(debt.Name, debt.Lender, debt.Owed, debt.PaidOffPercent,
        debt.InterestRate, debt.MonthlyPayment, debt.PayOffGoal, debt.OnTrack)
    {
        PaidOffOn = debt.Forecast.PaidOffOn,
        InterestLeft = debt.Forecast.Interest,
        FollowsAccount = debt.AccountName,
        SharedBy = debt.SharedBy,
        DealEndsOn = DealEndsOn(debt)
    };

    /// <summary>
    /// When a mortgage's deal ends, null for any other debt.
    /// </summary>
    /// <param name="debt">The debt.</param>
    private static DateOnly? DealEndsOn(Debt debt)
    {
        if (!debt.IsMortgage)
        {
            return null;
        }

        return debt.DealEndsOn;
    }

    /// <summary>
    /// More about a debt.
    /// </summary>
    /// <param name="debt">The debt.</param>
    /// <param name="monthlyPayment">Another amount to pay a month, null for none.</param>
    /// <param name="oneOffPayment">A lump sum to pay today, null for none.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<DebtDetails> DetailsAsync(Debt debt, decimal? monthlyPayment, decimal? oneOffPayment,
        CancellationToken cancellationToken)
    {
        DebtDetail detail = await debtsService.GetDebtAsync(debt.Id, cancellationToken);

        List<DebtPaymentFound> payments = detail.Payments
            .Take(MostPayments)
            .Select(x => new DebtPaymentFound(LocalDay.Of(timeProvider, x.PaidAt), x.Amount, x.AccountName,
                x.Description))
            .ToList();

        List<DebtOwed> history = detail.History
            .TakeLast(MostMonths)
            .Select(static x => new DebtOwed(x.On, x.Owed))
            .ToList();

        DebtAtPayment? atAnotherPayment = null;

        if (monthlyPayment is not null || oneOffPayment is not null)
        {
            // A lump sum alone keeps the monthly payment as it is
            decimal monthly = monthlyPayment ?? debt.MonthlyPayment;
            decimal oneOff = oneOffPayment ?? 0m;
            DebtForecast forecast = await debtsService.ForecastAsync(debt.Id, monthly, oneOff, cancellationToken);

            atAnotherPayment = new DebtAtPayment(monthly, oneOff, forecast.PaidOffOn, forecast.Months,
                forecast.Interest);
        }

        return new DebtDetails(debt.Name, debt.StartingBalance, debt.StartedOn, debt.Paid, payments,
            detail.Payments.Count > MostPayments, history, atAnotherPayment);
    }
}
