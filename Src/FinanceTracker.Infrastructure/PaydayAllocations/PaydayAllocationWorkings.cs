using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.Debts;
using FinanceTracker.Contracts.SavingsGoals;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.OpenBanking.Transfers;
using FinanceTracker.Domain.PaydayAllocations;
using FinanceTracker.Domain.PayPeriods;
using FinanceTracker.Infrastructure.Common.Persistence;
using FinanceTracker.Infrastructure.HouseholdMembers;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;
using PayPeriod = FinanceTracker.Domain.PayPeriods.PayPeriod;

namespace FinanceTracker.Infrastructure.PaydayAllocations;

/// <summary>
/// Works out a payday allocation for the current payday. It finds the amount, what the lines are for and the money
/// that left the account, then keeps the payday's record up to date, see <see cref="PaydayAllocationMonth"/>. Shared
/// by <see cref="PaydayAllocationService"/> and <see cref="PaydayAllocationSyncService"/>.
/// </summary>
internal sealed class PaydayAllocationWorkings
{
    private readonly Guid _userId;
    private readonly TimeProvider _timeProvider;
    private readonly IAccountScope _accountScope;
    private readonly IBudgetsService _budgetsService;
    private readonly ISavingsGoalsService _savingsGoalsService;
    private readonly IDebtsService _debtsService;
    private readonly IBillsService _billsService;
    private readonly IYearlyCostsService _yearlyCostsService;

    /// <param name="userId">The user whose allocation it is.</param>
    /// <param name="timeProvider">Today.</param>
    /// <param name="accountScope">Which accounts the user can see.</param>
    /// <param name="budgetsService">The user's budgets.</param>
    /// <param name="savingsGoalsService">The user's savings goals.</param>
    /// <param name="debtsService">The user's debts.</param>
    /// <param name="billsService">The user's bills.</param>
    /// <param name="yearlyCostsService">The user's yearly costs.</param>
    public PaydayAllocationWorkings(Guid userId, TimeProvider timeProvider, IAccountScope accountScope,
        IBudgetsService budgetsService, ISavingsGoalsService savingsGoalsService, IDebtsService debtsService,
        IBillsService billsService, IYearlyCostsService yearlyCostsService)
    {
        _userId = userId;
        _timeProvider = timeProvider;
        _accountScope = accountScope;
        _budgetsService = budgetsService;
        _savingsGoalsService = savingsGoalsService;
        _debtsService = debtsService;
        _billsService = billsService;
        _yearlyCostsService = yearlyCostsService;
    }

    /// <summary>
    /// Works <paramref name="allocation"/> out for the current payday, bringing the payday's record up to date as
    /// <paramref name="recordUse"/> says.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="allocation">The allocation.</param>
    /// <param name="recordUse">What to do with the payday's record.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<WorkedOutPayday> WorkOutAsync(FinanceTrackerContext context, PaydayAllocation allocation,
        PaydayRecordUse recordUse, CancellationToken cancellationToken)
    {
        PaySchedule? schedule = await context.PaySchedules.OwnedBy(_userId).AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);

        DateOnly today = _timeProvider.Today;
        PayCalendar calendar = schedule?.Calendar(today) ?? PayCalendar.CalendarMonths;
        PayPeriod period = calendar.Containing(today);

        if (allocation.Basis == AllocationBasis.HouseholdPay)
        {
            return await WorkOutHouseholdAsync(context, allocation, schedule, calendar, period, recordUse,
                cancellationToken);
        }

        PaydayAmount amount = await AmountAsync(context, allocation, schedule, calendar, period, cancellationToken);
        AllocationTargets targets = await TargetsAsync(allocation, period, cancellationToken);

        PaydayAllocationMonth? month = await MonthAsync(context, period, recordUse, cancellationToken);
        List<AllocationMoneyOut> moneyOut = [];

        if (month is not null)
        {
            DateOnly since = MoneySince(schedule, period, today);
            HashSet<Guid> used = await UsedBeforeAsync(context, calendar, period, since, cancellationToken);
            moneyOut = await MoneyOutAsync(context, allocation.AccountId, since, period.End, used, cancellationToken);
        }

        AllocationResult result = PaydayAllocationCalculator.Allocate(amount.Amount, allocation.Lines, targets);
        WorkedOutPayday worked = new(period, amount, targets, moneyOut, result, month);

        return Rework(allocation, worked);
    }

    /// <summary>
    /// Works the lines out again from what was found, e.g. after an amount for this payday changed, then brings the
    /// payday's record up to date.
    /// </summary>
    /// <param name="allocation">The allocation.</param>
    /// <param name="worked">What was found.</param>
    public static WorkedOutPayday Rework(PaydayAllocation allocation, WorkedOutPayday worked)
    {
        if (worked.Month is not { } month)
        {
            return worked;
        }

        if (worked.Household is { } household)
        {
            List<PotEarner> earners = [.. household.Pot.Shares.Select(static x => x.Earner)];

            HouseholdPot pot = HouseholdPotCalculator.Share(allocation.AccountId, allocation.Sharing!.Value, earners,
                allocation.Lines, worked.Targets, month.AmountsThisMonth(), allocation.RestAccountId);

            month.Refresh(pot, household.MoneyIn, worked.MoneyOut);

            return worked with
            {
                Amount = new PaydayAmount(pot.Result.Amount, pot.IsExpected),
                Result = pot.Result,
                Household = household with { Pot = pot }
            };
        }

        AllocationResult result = PaydayAllocationCalculator.Allocate(worked.Amount.Amount, allocation.Lines,
            worked.Targets, month.AmountsThisMonth());

        month.Refresh(result, worked.Amount.IsExpected);
        month.TickOffBy(worked.MoneyOut);

        return worked with { Result = result };
    }

    /// <summary>
    /// Works the household's pay out for the current payday, everyone paying into the shared account.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="allocation">The allocation.</param>
    /// <param name="schedule">The user's pay, null when none has been found.</param>
    /// <param name="calendar">The user's periods.</param>
    /// <param name="period">The period today is in.</param>
    /// <param name="recordUse">What to do with the payday's record.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<WorkedOutPayday> WorkOutHouseholdAsync(FinanceTrackerContext context,
        PaydayAllocation allocation, PaySchedule? schedule, PayCalendar calendar, PayPeriod period,
        PaydayRecordUse recordUse, CancellationToken cancellationToken)
    {
        DateOnly today = _timeProvider.Today;
        AccountsInView everything = await _accountScope.ResolveAllAsync(context, cancellationToken);

        List<HouseholdEarner> household =
            await HouseholdEarners.ForAsync(context, _userId, everything, cancellationToken);

        List<PotEarner> earners = Earners(allocation, household, period, today);
        List<PaydayBillDue> bills = await BillsDueAsync(period, everything, cancellationToken);

        AllocationTargets targets = await TargetsAsync(allocation, period, cancellationToken);
        Dictionary<Guid, decimal> fromThePot = BillsFromThePot(allocation, bills);
        targets = targets with { BillsByAccount = fromThePot, BillsDue = fromThePot.Values.Sum() };

        HouseholdPot pot = HouseholdPotCalculator.Share(allocation.AccountId, allocation.Sharing!.Value, earners,
            allocation.Lines, targets, restAccountId: allocation.RestAccountId);

        PaydayAllocationMonth? month = await MonthAsync(context, period, recordUse, cancellationToken);
        List<AllocationMoneyOut> moneyOut = [];
        List<AllocationMoneyIn> moneyIn = [];

        if (month is not null)
        {
            DateOnly since = MoneySince(schedule, period, today);
            HashSet<Guid> used = await UsedBeforeAsync(context, calendar, period, since, cancellationToken);

            foreach (Guid accountId in new[] { allocation.AccountId, allocation.RestAccountId }.OfType<Guid>())
            {
                List<AllocationMoneyOut> left =
                    await MoneyOutAsync(context, accountId, since, period.End, used, cancellationToken);

                moneyOut.AddRange(left.Select(x => x with
                {
                    FromAccountId = accountId, ToAccountId = ShownAs(everything, x.ToAccountId)
                }));
            }

            moneyIn = await MoneyInAsync(context, allocation.AccountId, since, period.End, used, everything,
                cancellationToken);
        }

        WorkedOutPayday worked = new(period, new PaydayAmount(pot.Result.Amount, pot.IsExpected), targets, moneyOut,
            pot.Result, month, new WorkedOutHousehold(pot, household.Find(static x => x.IsYou)?.HouseholdMemberId,
                moneyIn, bills));

        return Rework(allocation, worked);
    }

    /// <summary>
    /// The first day money counts towards this payday. That's the day pay came in when it came early, as it can be
    /// moved from then, otherwise the day the period starts.
    /// </summary>
    /// <param name="schedule">The user's pay, null when none has been found.</param>
    /// <param name="period">The period today is in.</param>
    /// <param name="today">Today where the user is.</param>
    private static DateOnly MoneySince(PaySchedule? schedule, PayPeriod period, DateOnly today)
    {
        if (schedule?.ArrivedFor(period, today) is { } arrived && arrived < period.Start)
        {
            return arrived;
        }

        return period.Start;
    }

    /// <summary>
    /// The transactions that ticked off the payday before, which don't count again when pay came early and the two
    /// overlap. Empty when they don't.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="calendar">The user's periods.</param>
    /// <param name="period">The period today is in.</param>
    /// <param name="since">The first day money counts from.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<HashSet<Guid>> UsedBeforeAsync(FinanceTrackerContext context, PayCalendar calendar,
        PayPeriod period, DateOnly since, CancellationToken cancellationToken)
    {
        if (since >= period.Start)
        {
            return [];
        }

        PayPeriod before = calendar.Containing(period.Start.AddDays(-1));

        PaydayAllocationMonth? monthBefore = await context.PaydayAllocationMonths.OwnedBy(_userId)
            .WhereEncryptedEquals(x => x.Key, PaydayAllocationMonth.KeyFor(before.Start), context)
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);

        if (monthBefore is null)
        {
            return [];
        }

        return
        [
            .. monthBefore.Lines.Select(static x => x.TransactionId).OfType<Guid>(),
            .. monthBefore.Transfers.Select(static x => x.TransactionId).OfType<Guid>()
        ];
    }

    /// <summary>
    /// What each person who pays in is paid. Pay FinTrack follows is expected until it's seen this period, and an
    /// income typed in on the Household page is taken as it is.
    /// </summary>
    /// <param name="allocation">The allocation.</param>
    /// <param name="household">The user's household.</param>
    /// <param name="period">The period today is in.</param>
    /// <param name="today">Today where the user is.</param>
    private static List<PotEarner> Earners(PaydayAllocation allocation, List<HouseholdEarner> household,
        PayPeriod period, DateOnly today)
    {
        List<PotEarner> earners = [];

        foreach (AllocationPayer payer in allocation.Payers)
        {
            HouseholdEarner? earner = household.Find(x => x.HouseholdMemberId == payer.MemberId);

            if (earner is null)
            {
                continue;
            }

            bool isExpected = earner.Pay is { } pay && pay.ArrivedFor(period, today) is null;
            earners.Add(new PotEarner(payer, earner.Name ?? string.Empty, earner.Monthly, isExpected));
        }

        return earners;
    }

    /// <summary>
    /// The bills the shared account covers, all but those paid from an account someone's paid into, which is what they
    /// keep money back for.
    /// </summary>
    /// <param name="allocation">The allocation.</param>
    /// <param name="bills">The bills due.</param>
    /// <returns>What's due, by the account it's paid from.</returns>
    private static Dictionary<Guid, decimal> BillsFromThePot(PaydayAllocation allocation,
        List<PaydayBillDue> bills) => bills
        .Where(x => x.AccountId == allocation.AccountId ||
                    allocation.Payers.All(payer => payer.AccountId != x.AccountId))
        .GroupBy(static x => x.AccountId, static x => x.Amount)
        .ToDictionary(static x => x.Key, static x => x.Sum());

    /// <summary>
    /// Each time a bill is due during the period, paid or not, so a transfer keeps its amount as they're paid.
    /// </summary>
    /// <param name="period">The period today is in.</param>
    /// <param name="everything">Every account the user can see.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<PaydayBillDue>> BillsDueAsync(PayPeriod period, AccountsInView everything,
        CancellationToken cancellationToken)
    {
        Contracts.Bills.BillMonthOverview month =
            await _billsService.GetMonthAsync(period.Year, period.Month, ignoreView: true, cancellationToken);

        return month.Bills
            .SelectMany(static x => x.Periods, (bill, due) => new PaydayBillDue(
                everything.ShownAs(bill.Bill.AccountId), bill.Bill.Name, due.Due, Math.Max(due.Expected, due.Paid)))
            .Where(x => period.Contains(x.Due))
            .ToList();
    }

    /// <summary>
    /// The settled money that arrived in the shared account for this payday, with who or where it's matched as coming
    /// from.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="accountId">The shared account.</param>
    /// <param name="since">The first day to look at.</param>
    /// <param name="until">The last.</param>
    /// <param name="used">The transactions that counted for the payday before.</param>
    /// <param name="everything">Every account the user can see.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<AllocationMoneyIn>> MoneyInAsync(FinanceTrackerContext context, Guid accountId,
        DateOnly since, DateOnly until, HashSet<Guid> used, AccountsInView everything,
        CancellationToken cancellationToken)
    {
        List<BankTransaction> arrived = await SettledMoneyInAsync(context, accountId, since, until.AddDays(1),
            cancellationToken);

        TimeZoneInfo timeZone = _timeProvider.LocalTimeZone;
        List<AllocationMoneyIn> moneyIn = [];

        foreach (BankTransaction transaction in arrived)
        {
            if (used.Contains(transaction.Id) ||
                transaction.Transfer is not { Decision: TransferDecision.Transfer } transfer)
            {
                continue;
            }

            DateTime arrivedAt = TimeZoneInfo.ConvertTimeFromUtc(transaction.OccurredAt, timeZone);

            moneyIn.Add(new AllocationMoneyIn(transaction.Id, transaction.Amount, DateOnly.FromDateTime(arrivedAt),
                ShownAs(everything, transfer.PartnerAccountId), transfer.PartnerHouseholdMemberId));
        }

        return moneyIn;
    }

    /// <summary>
    /// The account <paramref name="accountId"/> shows as, the shown copy for a joint account's hidden one.
    /// </summary>
    /// <param name="everything">Every account the user can see.</param>
    /// <param name="accountId">The account, null for none.</param>
    private static Guid? ShownAs(AccountsInView everything, Guid? accountId)
    {
        if (accountId is not { } id)
        {
            return null;
        }

        return everything.ShownAs(id);
    }

    /// <summary>
    /// The record of the payday starting <paramref name="period"/>, a new one when there's none yet.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="period">The pay period.</param>
    /// <param name="recordUse">What to do with it.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<PaydayAllocationMonth?> MonthAsync(FinanceTrackerContext context, PayPeriod period,
        PaydayRecordUse recordUse, CancellationToken cancellationToken)
    {
        if (recordUse == PaydayRecordUse.None)
        {
            return null;
        }

        IQueryable<PaydayAllocationMonth> months = context.PaydayAllocationMonths.OwnedBy(_userId)
            .WhereEncryptedEquals(x => x.Key, PaydayAllocationMonth.KeyFor(period.Start), context);

        if (recordUse == PaydayRecordUse.Read)
        {
            months = months.AsNoTracking();
        }

        PaydayAllocationMonth? month = await months.SingleOrDefaultAsync(cancellationToken);

        if (month is not null)
        {
            return month;
        }

        month = new PaydayAllocationMonth(_userId, period.Start, period.End.AddDays(1));

        if (recordUse == PaydayRecordUse.Track)
        {
            context.PaydayAllocationMonths.Add(month);
        }

        return month;
    }

    /// <summary>
    /// The settled money that left <paramref name="accountId"/> for this payday, with the account it was moved to when
    /// it's a transfer.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="accountId">The account.</param>
    /// <param name="since">The first day to look at.</param>
    /// <param name="until">The last.</param>
    /// <param name="used">The transactions that counted for the payday before.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<AllocationMoneyOut>> MoneyOutAsync(FinanceTrackerContext context, Guid accountId,
        DateOnly since, DateOnly until, HashSet<Guid> used, CancellationToken cancellationToken)
    {
        List<BankTransaction> settled =
            await SettledAsync(context, accountId, since, until.AddDays(1), cancellationToken);

        TimeZoneInfo timeZone = _timeProvider.LocalTimeZone;

        return [.. settled.Where(x => x.Amount < 0 && !used.Contains(x.Id)).Select(x => new AllocationMoneyOut(x.Id,
            -x.Amount, DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(x.OccurredAt, timeZone)), MovedTo(x)))];
    }

    /// <summary>
    /// The user's own account <paramref name="transaction"/> moved money to, null when it isn't a transfer.
    /// </summary>
    /// <param name="transaction">Money that left an account.</param>
    private static Guid? MovedTo(BankTransaction transaction)
    {
        if (transaction.Transfer is { Decision: TransferDecision.Transfer } transfer)
        {
            return transfer.PartnerAccountId;
        }

        return null;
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
        DateOnly today = _timeProvider.Today;
        DateOnly since = MoneySince(schedule, period, today);

        switch (allocation.Basis)
        {
            case AllocationBasis.FixedAmount:
                return new PaydayAmount(allocation.FixedAmount ?? 0, IsExpected: false);
            case AllocationBasis.AllMoneyIn:
                return await MoneyInOnPaydayAsync(context, allocation.AccountId, calendar, period, since,
                    cancellationToken);

            case AllocationBasis.MovedIn:
                return await MovedInAsync(context, allocation, calendar, period, since, cancellationToken);
            default:
                return PayAmount(schedule, period, today);
        }
    }

    /// <summary>
    /// The user's pay. Its latest amount, expected until this period's comes in.
    /// </summary>
    /// <param name="schedule">The user's pay, null when none has been found.</param>
    /// <param name="period">The period today is in.</param>
    /// <param name="today">Today where the user is.</param>
    private static PaydayAmount PayAmount(PaySchedule? schedule, PayPeriod period, DateOnly today)
    {
        if (schedule is null || schedule.IsOff)
        {
            return new PaydayAmount(0, IsExpected: true);
        }

        bool seen = schedule.ArrivedFor(period, today) is not null;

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
    /// <param name="payDay">The day this payday's pay came in, or is due.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<PaydayAmount> MoneyInOnPaydayAsync(FinanceTrackerContext context, Guid accountId,
        PayCalendar calendar, PayPeriod period, DateOnly payDay, CancellationToken cancellationToken)
    {
        decimal moneyIn = await MoneyInOnAsync(context, accountId, payDay, cancellationToken);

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
    /// <param name="since">The first day money counts from.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<PaydayAmount> MovedInAsync(FinanceTrackerContext context, PaydayAllocation allocation,
        PayCalendar calendar, PayPeriod period, DateOnly since, CancellationToken cancellationToken)
    {
        decimal movedIn = await MovedInDuringAsync(context, allocation, since, period.End, cancellationToken);

        if (movedIn > 0)
        {
            return new PaydayAmount(movedIn, IsExpected: false);
        }

        PayPeriod before = calendar.Containing(period.Start.AddDays(-1));

        decimal lastTime = await MovedInDuringAsync(context, allocation, before.Start, before.End,
            cancellationToken);

        return new PaydayAmount(lastTime, IsExpected: true);
    }

    /// <summary>
    /// The settled money moved into the allocation's account from its other account between two days, where the user
    /// is.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="allocation">The allocation.</param>
    /// <param name="since">The first day.</param>
    /// <param name="until">The last day.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<decimal> MovedInDuringAsync(FinanceTrackerContext context, PaydayAllocation allocation,
        DateOnly since, DateOnly until, CancellationToken cancellationToken)
    {
        List<BankTransaction> moneyIn = await SettledMoneyInAsync(context, allocation.AccountId, since,
            until.AddDays(1), cancellationToken);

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
        List<BankTransaction> settled = await SettledAsync(context, accountId, from, until, cancellationToken);

        return [.. settled.Where(static x => x.Amount > 0)];
    }

    /// <summary>
    /// The settled transactions of an account from one day up to another, where the user is.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="accountId">The account.</param>
    /// <param name="from">The first day.</param>
    /// <param name="until">The day after the last.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<BankTransaction>> SettledAsync(FinanceTrackerContext context, Guid accountId,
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

        return [.. transactions.Where(x => x.OccurredAt >= fromUtc && x.OccurredAt < untilUtc && !x.IsPending)];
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
    /// The user's debts, each asking what their chosen payoff plan pays it this month. A debt the plan leaves out, a
    /// mortgage while those are left out, asks its own payment.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<Dictionary<Guid, AllocationDebt>> DebtsAsync(CancellationToken cancellationToken)
    {
        DebtPayoffPlan plan = await _debtsService.GetPayoffPlanAsync(null, ignoreView: true, cancellationToken);

        Dictionary<Guid, decimal> planned = plan.Chosen.Debts.ToDictionary(static x => x.DebtId,
            static x => x.ThisMonth);

        return await _debtsService.GetDebtsAsync(cancellationToken).ToDictionaryAsync(static x => x.Id,
            x => new AllocationDebt(x.Id, x.Name, planned.GetValueOrDefault(x.Id, x.MonthlyPayment), x.Owed),
            cancellationToken: cancellationToken);
    }

    /// <summary>
    /// The budgets, goals, debts, bills due and yearly costs that the allocation's lines can be for, as they stand this
    /// period. All they see counts, whichever view they chose, so the Just me switch never changes an allocation or the
    /// payday's record a sync saves.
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
            BudgetMonthOverview month =
                await _budgetsService.GetMonthAsync(period.Year, period.Month, ignoreView: true, cancellationToken);

            budgets = month.Budgets.ToDictionary(static x => x.BudgetId,
                static x => new AllocationBudget(x.BudgetId, x.Name, x.Limit, x.CarriedIn));
        }

        Dictionary<Guid, AllocationGoal> goals = [];

        if (kinds.Contains(AllocationLineKind.SavingsGoal))
        {
            List<OneOffBudgetStatus> oneOffs =
                await _budgetsService.GetOneOffStatusesAsync(ignoreView: true, cancellationToken);

            goals = await _savingsGoalsService.GetSavingsGoalsAsync(cancellationToken).ToDictionaryAsync(
                static x => x.Id,
                x => new AllocationGoal(x.Id, x.Name, x.MonthlyContribution,
                    IsReached: x.Target > 0 && x.Saved >= x.Target, SetAsideFor(x, oneOffs)),
                cancellationToken: cancellationToken);
        }

        Dictionary<Guid, AllocationDebt> debts = [];

        if (kinds.Contains(AllocationLineKind.Debt))
        {
            debts = await DebtsAsync(cancellationToken);
        }

        decimal billsDue = 0;

        if (kinds.Contains(AllocationLineKind.Bills))
        {
            billsDue = await BillsDueAsync(allocation.AccountId, period, cancellationToken);
        }

        decimal yearlyCosts = 0;

        if (kinds.Contains(AllocationLineKind.YearlyCosts))
        {
            Contracts.YearlyCosts.YearlyCosts costs =
                await _yearlyCostsService.GetYearlyCostsAsync(ignoreView: true, cancellationToken);

            yearlyCosts = costs.SetAsidePerMonth;
        }

        return new AllocationTargets(budgets, goals, debts, billsDue, yearlyCosts);
    }

    /// <summary>
    /// What to put aside a month in a goal for the one-off budget it saves for, null when it asks its own monthly
    /// amount. Nothing once the budget has started, so a trip that's over doesn't go on being saved for, unless the
    /// goal has been given a new date to save towards.
    /// </summary>
    /// <param name="goal">The goal.</param>
    /// <param name="oneOffs">The user's one-off budgets.</param>
    private static decimal? SetAsideFor(SavingsGoal goal, List<OneOffBudgetStatus> oneOffs)
    {
        List<OneOffBudgetStatus> savedFor = [.. oneOffs.Where(x => x.SavingsGoalId == goal.Id)];
        OneOffBudgetStatus? upcoming = savedFor.Find(static x => x.State == OneOffBudgetState.Upcoming);

        if (upcoming is not null)
        {
            return upcoming.SetAsidePerMonth;
        }

        if (goal.TargetDate is { } targetDate &&
            savedFor.Exists(x => x.StartsOn == DateOnly.FromDateTime(targetDate)))
        {
            return 0;
        }

        return null;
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
            await _billsService.GetMonthAsync(period.Year, period.Month, ignoreView: true, cancellationToken);

        return month.Bills
            .Where(x => x.Bill.AccountId == accountId)
            .SelectMany(static x => x.Periods)
            .Where(x => period.Contains(x.Due))
            .Sum(static x => Math.Max(x.Expected - x.Paid, 0));
    }
}
