using FinanceTracker.Contracts;
using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.OpenBanking.Transfers;
using FinanceTracker.Domain.PaydayAllocations;
using FinanceTracker.Domain.PayPeriods;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Common.Persistence;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ContractBasis = FinanceTracker.Contracts.PaydayAllocations.AllocationBasis;
using ContractLineKind = FinanceTracker.Contracts.PaydayAllocations.AllocationLineKind;
using AllocationBasis = FinanceTracker.Domain.PaydayAllocations.AllocationBasis;
using AllocationLineKind = FinanceTracker.Domain.PaydayAllocations.AllocationLineKind;
using PayPeriod = FinanceTracker.Domain.PayPeriods.PayPeriod;

namespace FinanceTracker.Infrastructure.PaydayAllocations;

/// <inheritdoc cref="IPaydayAllocationService"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IPaydayAllocationService>]
public class PaydayAllocationService : ServiceBase<PaydayAllocationService>, IPaydayAllocationService
{
    private readonly TimeProvider _timeProvider;
    private readonly IAccountScope _accountScope;
    private readonly IBudgetsService _budgetsService;
    private readonly ISavingsGoalsService _savingsGoalsService;
    private readonly IDebtsService _debtsService;
    private readonly IBillsService _billsService;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="accountScope">Which accounts the user can see.</param>
    /// <param name="budgetsService">Gives the budgets' months.</param>
    /// <param name="savingsGoalsService">Gives the savings goals.</param>
    /// <param name="debtsService">Gives the debts.</param>
    /// <param name="billsService">Gives the bills due.</param>
    public PaydayAllocationService(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory,
        ILogger<PaydayAllocationService> logger, TimeProvider timeProvider, IAccountScope accountScope,
        IBudgetsService budgetsService, ISavingsGoalsService savingsGoalsService, IDebtsService debtsService,
        IBillsService billsService) : base(currentUser, financeTrackerContextFactory, logger)
    {
        _timeProvider = timeProvider;
        _accountScope = accountScope;
        _budgetsService = budgetsService;
        _savingsGoalsService = savingsGoalsService;
        _debtsService = debtsService;
        _billsService = billsService;
    }

    /// <inheritdoc/>
    public async Task<YourPaydayAllocation> GetAllocationAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        PaydayAllocation? allocation = await context.PaydayAllocations.OwnedBy(UserId).AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);
        if (allocation is null)
        {
            return await SuggestAsync(context, cancellationToken);
        }

        return await ToYourAsync(context, allocation, isSetUp: true, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<PaydayAllocationChoices> GetChoicesAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        AccountsInView view = await _accountScope.ResolveAllAsync(context, cancellationToken);
        Dictionary<Guid, string> accountNames = await view.LabelsAsync(context, cancellationToken);

        List<Contracts.Budgets.Budget> budgets =
            await _budgetsService.GetBudgetsAsync(cancellationToken).ToListAsync(cancellationToken);

        List<Contracts.SavingsGoals.SavingsGoal> goals =
            await _savingsGoalsService.GetSavingsGoalsAsync(cancellationToken).ToListAsync(cancellationToken);

        List<Contracts.Debts.Debt> debts =
            await _debtsService.GetDebtsAsync(cancellationToken).ToListAsync(cancellationToken);

        return new PaydayAllocationChoices
        {
            Accounts = ByName(accountNames.Select(static x => new PaydayAllocationChoice { Id = x.Key, Name = x.Value })),
            Budgets = ByName(budgets.Select(static x => new PaydayAllocationChoice
                { Id = x.Id, Name = x.Name, AccountId = PaydayAllocationSuggestion.OnlyAccount(x) })),
            SavingsGoals = ByName(goals.Select(static x => new PaydayAllocationChoice
                { Id = x.Id, Name = x.Name, AccountId = x.AccountId })),
            Debts = ByName(debts.Select(static x => new PaydayAllocationChoice
                { Id = x.Id, Name = x.Name, AccountId = x.AccountId }))
        };
    }

    /// <inheritdoc/>
    public async Task<YourPaydayAllocation> SaveAllocationAsync(SavePaydayAllocation allocation,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(allocation);

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        await EnsureTheUserSeesAsync(context, allocation, cancellationToken);
        List<AllocationLine> lines = [.. allocation.Lines.Select(PaydayAllocationMapper.ToDomain)];

        PaydayAllocation? saved = await context.PaydayAllocations.OwnedBy(UserId)
            .SingleOrDefaultAsync(cancellationToken);
        if (saved is null)
        {
            saved = new PaydayAllocation(UserId, allocation.AccountId, (AllocationBasis)allocation.Basis,
                allocation.FixedAmount, allocation.FromAccountId);
            context.PaydayAllocations.Add(saved);
        }
        else
        {
            saved.ChangeSource(allocation.AccountId, (AllocationBasis)allocation.Basis, allocation.FixedAmount,
                allocation.FromAccountId);
        }

        saved.ReplaceLines(lines);

        await context.SaveChangesAsync(cancellationToken);

        Logger.LogChangedTheir(UserId, "saved", "payday allocation");

        return await ToYourAsync(context, saved, isSetUp: true, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<bool> DeleteAllocationAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        PaydayAllocation? allocation = await context.PaydayAllocations.OwnedBy(UserId)
            .SingleOrDefaultAsync(cancellationToken);
        if (allocation is null)
        {
            return false;
        }

        context.PaydayAllocations.Remove(allocation);

        await context.SaveChangesAsync(cancellationToken);

        Logger.LogChangedTheir(UserId, "deleted", "payday allocation");

        return true;
    }

    /// <summary>
    /// A starting allocation for a user who hasn't set one up, see <see cref="PaydayAllocationSuggestion"/>. It's
    /// for the account their pay arrives in, and worked out for this payday once that's known.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<YourPaydayAllocation> SuggestAsync(FinanceTrackerContext context,
        CancellationToken cancellationToken)
    {
        AccountsInView view = await _accountScope.ResolveAllAsync(context, cancellationToken);
        PaySchedule? schedule = await context.PaySchedules.OwnedBy(UserId).AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);

        Guid? accountId = null;
        if (schedule is { IsOff: false } && view.Contains(schedule.AccountId))
        {
            accountId = schedule.AccountId;
        }

        List<Contracts.Budgets.Budget> budgets =
            await _budgetsService.GetBudgetsAsync(cancellationToken).ToListAsync(cancellationToken);
        List<Contracts.SavingsGoals.SavingsGoal> goals =
            await _savingsGoalsService.GetSavingsGoalsAsync(cancellationToken).ToListAsync(cancellationToken);

        List<Contracts.Debts.Debt> debts =
            await _debtsService.GetDebtsAsync(cancellationToken).ToListAsync(cancellationToken);

        bool hasBills = await _billsService.GetBillsAsync(cancellationToken)
            .AnyAsync(static x => x.EndedOn is null, cancellationToken);

        List<AllocationLine> lines =
            PaydayAllocationSuggestion.Lines(accountId, budgets, goals, debts, hasBills, view.Contains);

        if (accountId is not { } account)
        {
            return new YourPaydayAllocation { Lines = [.. lines.Select(PaydayAllocationMapper.ToContract)] };
        }

        PaydayAllocation suggested = new(UserId, account, AllocationBasis.Pay, fixedAmount: null);
        suggested.ReplaceLines(lines);
        return await ToYourAsync(context, suggested, isSetUp: false, cancellationToken);
    }

    /// <summary>
    /// The name of the account an allocation's money is moved in from, empty when there's none or it's gone.
    /// </summary>
    /// <param name="allocation">The allocation.</param>
    /// <param name="accountNames">The accounts the user sees by name.</param>
    private static string FromAccountName(PaydayAllocation allocation, Dictionary<Guid, string> accountNames)
    {
        if (allocation.FromAccountId is not { } from)
        {
            return string.Empty;
        }

        return accountNames.GetValueOrDefault(from, string.Empty);
    }

    /// <summary>
    /// <paramref name="choices"/> by name.
    /// </summary>
    /// <param name="choices">The choices.</param>
    private static List<PaydayAllocationChoice> ByName(IEnumerable<PaydayAllocationChoice> choices) =>
        [.. choices.OrderBy(static x => x.Name, StringComparer.CurrentCultureIgnoreCase)];

    /// <summary>
    /// Checks the account, every destination account and every line's budget, goal or debt is one the user sees.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="allocation">The allocation being saved.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NotFoundException">One isn't.</exception>
    private async Task EnsureTheUserSeesAsync(FinanceTrackerContext context, SavePaydayAllocation allocation,
        CancellationToken cancellationToken)
    {
        AccountsInView view = await _accountScope.ResolveAllAsync(context, cancellationToken);
        if (!view.Contains(allocation.AccountId))
        {
            throw new NotFoundException("You have no account with that id");
        }

        if (allocation.FromAccountId is { } from && !view.Contains(from))
        {
            throw new NotFoundException("You have no account with that id to move money in from");
        }

        foreach (PaydayAllocationLine line in allocation.Lines)
        {
            if (line.DestinationAccountId is { } destination && !view.Contains(destination))
            {
                throw new NotFoundException("You have no account with that id to move money to");
            }
        }

        await EnsureTargetsAsync(allocation.Lines, ContractLineKind.Budget, "budget",
            () => _budgetsService.GetBudgetsAsync(cancellationToken).Select(static x => x.Id), cancellationToken);

        await EnsureTargetsAsync(allocation.Lines, ContractLineKind.SavingsGoal, "savings goal",
            () => _savingsGoalsService.GetSavingsGoalsAsync(cancellationToken).Select(static x => x.Id),
            cancellationToken);

        await EnsureTargetsAsync(allocation.Lines, ContractLineKind.Debt, "debt",
            () => _debtsService.GetDebtsAsync(cancellationToken).Select(static x => x.Id), cancellationToken);
    }

    /// <summary>
    /// Checks every line of <paramref name="kind"/> is for one of the user's, only reading them when there's such a
    /// line.
    /// </summary>
    /// <param name="lines">The lines being saved.</param>
    /// <param name="kind">The kind of line to check.</param>
    /// <param name="what">What the kind is for, for the message.</param>
    /// <param name="visibleIds">The ids of those the user sees.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NotFoundException">A line is for one they don't see.</exception>
    private static async Task EnsureTargetsAsync(List<PaydayAllocationLine> lines, ContractLineKind kind, string what,
        Func<IAsyncEnumerable<Guid>> visibleIds, CancellationToken cancellationToken)
    {
        List<Guid> wanted = [.. lines.Where(x => x.Kind == kind && x.TargetId is not null)
            .Select(static x => x.TargetId!.Value)];
        if (wanted.Count == 0)
        {
            return;
        }

        HashSet<Guid> visible = await visibleIds().ToHashSetAsync(cancellationToken: cancellationToken);
        if (!wanted.All(visible.Contains))
        {
            throw new NotFoundException($"You have no {what} with that id");
        }
    }

    /// <summary>
    /// The user's allocation, or the one suggested, as the API sends it, worked out for this payday.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="allocation">The allocation.</param>
    /// <param name="isSetUp">Whether it's the user's own rather than a suggestion.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<YourPaydayAllocation> ToYourAsync(FinanceTrackerContext context, PaydayAllocation allocation,
        bool isSetUp, CancellationToken cancellationToken)
    {
        AccountsInView view = await _accountScope.ResolveAllAsync(context, cancellationToken);
        Dictionary<Guid, string> accountNames = await view.LabelsAsync(context, cancellationToken);

        PaySchedule? schedule = await context.PaySchedules.OwnedBy(UserId).AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);
        DateOnly today = _timeProvider.Today;
        PayCalendar calendar = schedule?.Calendar(today) ?? PayCalendar.CalendarMonths;
        PayPeriod period = calendar.Containing(today);

        PaydayAmount amount = await AmountAsync(context, allocation, schedule, calendar, period, cancellationToken);
        AllocationTargets targets = await TargetsAsync(allocation, period, cancellationToken);
        AllocationResult result = PaydayAllocationCalculator.Allocate(amount.Amount, allocation.Lines, targets);

        return new YourPaydayAllocation
        {
            IsSetUp = isSetUp,
            AccountId = allocation.AccountId,
            AccountName = accountNames.GetValueOrDefault(allocation.AccountId, string.Empty),
            IsAccountMissing = !view.Contains(allocation.AccountId),
            Basis = (ContractBasis)allocation.Basis,
            FixedAmount = allocation.FixedAmount,
            FromAccountId = allocation.FromAccountId,
            FromAccountName = FromAccountName(allocation, accountNames),
            Lines = [.. allocation.Lines.Select(PaydayAllocationMapper.ToContract)],
            Payday = new AllocatedPayday
            {
                PayDay = period.Start,
                NextPayDay = period.End.AddDays(1),
                Amount = amount.Amount,
                IsExpected = amount.IsExpected,
                Lines = [.. result.Lines.Select(x => PaydayAllocationMapper.ToContract(x, accountNames))],
                Left = result.Left,
                ShortBy = result.ShortBy
            }
        };
    }

    /// <summary>
    /// What's shared out this payday, by the allocation's basis.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="allocation">The allocation.</param>
    /// <param name="schedule">The user's pay, null when none has been found.</param>
    /// <param name="calendar">The user's periods.</param>
    /// <param name="period">The period today is in.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<PaydayAmount> AmountAsync(FinanceTrackerContext context, PaydayAllocation allocation,
        PaySchedule? schedule, PayCalendar calendar, PayPeriod period, CancellationToken cancellationToken)
    {
        switch (allocation.Basis)
        {
            case AllocationBasis.FixedAmount:
                return new PaydayAmount(allocation.FixedAmount ?? 0, IsExpected: false);
            case AllocationBasis.AllMoneyIn:
                return await MoneyInOnPaydayAsync(context, allocation.AccountId, calendar, period, cancellationToken);
            case AllocationBasis.MovedIn:
                return await MovedInAsync(context, allocation, calendar, period, cancellationToken);
            default:
                return PayAmount(schedule, period);
        }
    }

    /// <summary>
    /// The user's pay. Its latest amount, expected until a pay day falls in this period.
    /// </summary>
    /// <param name="schedule">The user's pay, null when none has been found.</param>
    /// <param name="period">The period today is in.</param>
    private static PaydayAmount PayAmount(PaySchedule? schedule, PayPeriod period)
    {
        if (schedule is null || schedule.IsOff)
        {
            return new PaydayAmount(0, IsExpected: true);
        }

        bool seen = schedule.PayDays.Any(period.Contains);
        return new PaydayAmount(schedule.Amount, IsExpected: !seen);
    }

    /// <summary>
    /// Everything paid into the account on payday, settled, or what came in on the payday before until this one's
    /// arrives.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="accountId">The account the money arrives in.</param>
    /// <param name="calendar">The user's periods.</param>
    /// <param name="period">The period today is in.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<PaydayAmount> MoneyInOnPaydayAsync(FinanceTrackerContext context, Guid accountId,
        PayCalendar calendar, PayPeriod period, CancellationToken cancellationToken)
    {
        decimal moneyIn = await MoneyInOnAsync(context, accountId, period.Start, cancellationToken);
        if (moneyIn > 0)
        {
            return new PaydayAmount(moneyIn, IsExpected: false);
        }

        PayPeriod before = calendar.Containing(period.Start.AddDays(-1));
        decimal lastTime = await MoneyInOnAsync(context, accountId, before.Start, cancellationToken);
        return new PaydayAmount(lastTime, IsExpected: true);
    }

    /// <summary>
    /// The settled money moved into the account from the allocation's other account this period, by the transfers
    /// matched between them, or what was moved in the period before until this period's arrives.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="allocation">The allocation.</param>
    /// <param name="calendar">The user's periods.</param>
    /// <param name="period">The period today is in.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<PaydayAmount> MovedInAsync(FinanceTrackerContext context, PaydayAllocation allocation,
        PayCalendar calendar, PayPeriod period, CancellationToken cancellationToken)
    {
        decimal movedIn = await MovedInDuringAsync(context, allocation, period, cancellationToken);
        if (movedIn > 0)
        {
            return new PaydayAmount(movedIn, IsExpected: false);
        }

        PayPeriod before = calendar.Containing(period.Start.AddDays(-1));
        decimal lastTime = await MovedInDuringAsync(context, allocation, before, cancellationToken);
        return new PaydayAmount(lastTime, IsExpected: true);
    }

    /// <summary>
    /// The settled money moved into the allocation's account from its other account during a period, where the user
    /// is.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="allocation">The allocation.</param>
    /// <param name="period">The period.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<decimal> MovedInDuringAsync(FinanceTrackerContext context, PaydayAllocation allocation,
        PayPeriod period, CancellationToken cancellationToken)
    {
        List<BankTransaction> moneyIn = await SettledMoneyInAsync(context, allocation.AccountId, period.Start,
            period.End.AddDays(1), cancellationToken);

        return moneyIn
            .Where(x => x.Transfer is { Decision: TransferDecision.Transfer } transfer &&
                        transfer.PartnerAccountId == allocation.FromAccountId)
            .Sum(static x => x.Amount);
    }

    /// <summary>
    /// The settled money paid into an account from one day up to another, where the user is.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="accountId">The account.</param>
    /// <param name="from">The first day.</param>
    /// <param name="until">The day after the last.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<BankTransaction>> SettledMoneyInAsync(FinanceTrackerContext context, Guid accountId,
        DateOnly from, DateOnly until, CancellationToken cancellationToken)
    {
        TimeZoneInfo timeZone = _timeProvider.LocalTimeZone;
        DateTime fromUtc = TimeZoneInfo.ConvertTimeToUtc(from.ToDateTime(TimeOnly.MinValue), timeZone);
        DateTime untilUtc = TimeZoneInfo.ConvertTimeToUtc(until.ToDateTime(TimeOnly.MinValue), timeZone);

        // The day index is by UTC day, so a day either side, then narrowed to the user's days
        List<BankTransaction> transactions = await context.BankTransactions
            .Where(x => x.AccountId == accountId)
            .WhereEncryptedDayWithin(x => x.OccurredAt, fromUtc.AddDays(-1), untilUtc.AddDays(1), context)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return [.. transactions.Where(x => x.OccurredAt >= fromUtc && x.OccurredAt < untilUtc && !x.IsPending &&
                                           x.Amount > 0)];
    }

    /// <summary>
    /// The settled money paid into an account on a day where the user is.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="accountId">The account.</param>
    /// <param name="day">The day.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<decimal> MoneyInOnAsync(FinanceTrackerContext context, Guid accountId, DateOnly day,
        CancellationToken cancellationToken)
    {
        List<BankTransaction> moneyIn =
            await SettledMoneyInAsync(context, accountId, day, day.AddDays(1), cancellationToken);
        return moneyIn.Sum(static x => x.Amount);
    }

    /// <summary>
    /// The budgets, goals, debts and bills due that the allocation's lines can be for, as they stand this period.
    /// </summary>
    /// <param name="allocation">The allocation.</param>
    /// <param name="period">The period today is in.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<AllocationTargets> TargetsAsync(PaydayAllocation allocation, PayPeriod period,
        CancellationToken cancellationToken)
    {
        HashSet<AllocationLineKind> kinds = [.. allocation.Lines.Select(static x => x.Kind)];

        Dictionary<Guid, AllocationBudget> budgets = [];
        if (kinds.Contains(AllocationLineKind.Budget))
        {
            Contracts.Budgets.BudgetMonthOverview month =
                await _budgetsService.GetMonthAsync(period.Year, period.Month, cancellationToken);
            budgets = month.Budgets.ToDictionary(static x => x.BudgetId,
                static x => new AllocationBudget(x.BudgetId, x.Name, x.Limit, x.CarriedIn));
        }

        Dictionary<Guid, AllocationGoal> goals = [];
        if (kinds.Contains(AllocationLineKind.SavingsGoal))
        {
            goals = await _savingsGoalsService.GetSavingsGoalsAsync(cancellationToken).ToDictionaryAsync(
                static x => x.Id,
                static x => new AllocationGoal(x.Id, x.Name, x.MonthlyContribution,
                    IsReached: x.Target > 0 && x.Saved >= x.Target),
                cancellationToken: cancellationToken);
        }

        Dictionary<Guid, AllocationDebt> debts = [];
        if (kinds.Contains(AllocationLineKind.Debt))
        {
            debts = await _debtsService.GetDebtsAsync(cancellationToken).ToDictionaryAsync(static x => x.Id,
                static x => new AllocationDebt(x.Id, x.Name, x.MonthlyPayment, x.Owed),
                cancellationToken: cancellationToken);
        }

        decimal billsDue = 0;
        if (kinds.Contains(AllocationLineKind.Bills))
        {
            billsDue = await BillsDueAsync(allocation.AccountId, period, cancellationToken);
        }

        return new AllocationTargets(budgets, goals, debts, billsDue);
    }

    /// <summary>
    /// What's still to pay of the bills due from the account this period.
    /// </summary>
    /// <param name="accountId">The account the money arrives in.</param>
    /// <param name="period">The period today is in.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<decimal> BillsDueAsync(Guid accountId, PayPeriod period, CancellationToken cancellationToken)
    {
        Contracts.Bills.BillMonthOverview month =
            await _billsService.GetMonthAsync(period.Year, period.Month, cancellationToken);

        return month.Bills
            .Where(x => x.Bill.AccountId == accountId)
            .SelectMany(static x => x.Periods)
            .Where(x => period.Contains(x.Due))
            .Sum(static x => Math.Max(x.Expected - x.Paid, 0));
    }
}
