using System.ComponentModel;
using FinanceTracker.Contracts.Household;
using FinanceTracker.Contracts.PayPeriods;
using FinanceTracker.Contracts.Services;

namespace FinanceTracker.Ai.Tools.Pay;

/// <summary>
/// Tools for the user's pay.
/// </summary>
/// <param name="payPeriodsService">Reads the pay, the same as the budgets page.</param>
/// <param name="householdMemberService">Reads the household's income, the same as the dashboard.</param>
/// <param name="pageLinks">Makes the links to the pages its results can be checked on.</param>
public sealed class PayTools(IPayPeriodsService payPeriodsService, IHouseholdMemberService householdMemberService,
    PageLinks pageLinks)
{
    /// <summary>
    /// Goes with no pay.
    /// </summary>
    private const string NoPay =
        "FinTrack hasn't picked up any pay, which takes three payments from the same payer in three months. Say " +
        "that, rather than that the user isn't paid.";

    /// <summary>
    /// The user's pay.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    [AiTool("get_pay")]
    [Description("Shows the user's pay: how much, from whom, when it comes in, when it's next expected, and the " +
        "dates of the pay period today is in. Also any other regular income, and the household's monthly income " +
        "with each person's part.")]
    public async Task<PaySummary> GetPayAsync(CancellationToken cancellationToken = default)
    {
        YourPay yourPay = await payPeriodsService.GetYourPayAsync(cancellationToken);
        List<PayFound> incomes = [];

        await foreach (Income income in payPeriodsService.GetIncomesAsync(cancellationToken))
        {
            incomes.Add(ToFound(income));
        }

        PayFound? pay = yourPay.Pay is null ? null : ToFound(yourPay.Pay);
        DateOnly? nextPayOn = yourPay.FollowsPay ? yourPay.CurrentPeriod.End.AddDays(1) : null;
        bool nothingFound = pay is null && incomes.Count == 0;
        HouseholdIncome household = await householdMemberService.GetHouseholdIncomeAsync(cancellationToken);

        return new PaySummary(pay, yourPay.FollowsPay, yourPay.CurrentPeriod.Start, yourPay.CurrentPeriod.End,
            nextPayOn, incomes, nothingFound ? NoPay : ToolText.FromBanks, pageLinks.For(ToolLinks.Budgets))
        {
            HouseholdMonthlyIncome = household.IsKnown ? household.Monthly : null,
            Household = household.People.ConvertAll(ToFound)
        };
    }

    /// <summary>
    /// What a model sees of one person's income.
    /// </summary>
    /// <param name="person">The person.</param>
    private static EarnerFound ToFound(PersonIncome person)
    {
        string name = "You";

        if (!person.IsYou)
        {
            name = person.Name ?? "Someone in the household";
        }

        return new EarnerFound(name, person.Monthly, SourceText(person.Source));
    }

    /// <summary>
    /// Where an income comes from, in words.
    /// </summary>
    /// <param name="source">Where it comes from.</param>
    private static string SourceText(IncomeSource source) => source switch
    {
        IncomeSource.Pay => "Their pay as found in transactions",
        IncomeSource.Entered => "The monthly income given on the Household page",
        _ => "Not known"
    };

    /// <summary>
    /// What a model sees of an income.
    /// </summary>
    /// <param name="income">The income.</param>
    private static PayFound ToFound(Income income)
    {
        string paidOn = income.Kind == PayDayKind.LastWorkingDay
            ? "The month's last working day"
            : $"Day {income.Day} of the month, or the working day before";

        return new PayFound(income.Name, income.AccountName, income.Amount, paidOn, income.LastPaidOn);
    }
}
