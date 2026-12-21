using System.Globalization;
using FinanceTracker.Contracts.Bills;
using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.Debts;
using FinanceTracker.Contracts.Money;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Contracts.Reports.Category;
using FinanceTracker.Contracts.Reports.Inflation;
using FinanceTracker.Contracts.Reports.SpentInTimePeriod;
using FinanceTracker.Contracts.Reviews;
using FinanceTracker.Contracts.SavingsGoals;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Domain.Assets;
using FinanceTracker.Domain.PaydayAllocations;
using FinanceTracker.Domain.PayPeriods;
using FinanceTracker.Domain.Reviews;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Assets;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.PayPeriods;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ContractLineKind = FinanceTracker.Contracts.PaydayAllocations.AllocationLineKind;
using ContractProgress = FinanceTracker.Contracts.PaydayAllocations.AllocationLineProgress;

namespace FinanceTracker.Infrastructure.Reviews;

/// <inheritdoc cref="IReviewService"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IReviewService>]
public sealed class ReviewService : ServiceBase<ReviewService>, IReviewService
{
    /// <summary>
    /// How many periods before the money in and out is averaged over.
    /// </summary>
    public const int AveragePeriods = 3;

    private readonly TimeProvider _timeProvider;
    private readonly IBudgetsService _budgetsService;
    private readonly IReportService _reportService;
    private readonly ITransactionsService _transactionsService;
    private readonly ISavingsGoalsService _savingsGoalsService;
    private readonly IDebtsService _debtsService;
    private readonly INetWorthService _netWorthService;
    private readonly IBillsService _billsService;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="budgetsService">Gives the budgets and the period.</param>
    /// <param name="reportService">Gives money in and out and spending by category.</param>
    /// <param name="transactionsService">Gives the transactions.</param>
    /// <param name="savingsGoalsService">Gives the savings goals and their history.</param>
    /// <param name="debtsService">Gives the debts and their payments.</param>
    /// <param name="netWorthService">Gives net worth over time.</param>
    /// <param name="billsService">Gives the bills.</param>
    public ReviewService(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<ReviewService> logger,
        TimeProvider timeProvider, IBudgetsService budgetsService, IReportService reportService,
        ITransactionsService transactionsService, ISavingsGoalsService savingsGoalsService,
        IDebtsService debtsService, INetWorthService netWorthService, IBillsService billsService)
        : base(currentUser, financeTrackerContextFactory, logger)
    {
        _timeProvider = timeProvider;
        _budgetsService = budgetsService;
        _reportService = reportService;
        _transactionsService = transactionsService;
        _savingsGoalsService = savingsGoalsService;
        _debtsService = debtsService;
        _netWorthService = netWorthService;
        _billsService = billsService;
    }

    /// <inheritdoc/>
    public async Task<MonthlyReview> GetMonthAsync(int year, int month, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(month, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(month, 12);

        DateOnly today = _timeProvider.Today;
        TimeZoneInfo timeZone = _timeProvider.LocalTimeZone;
        PayCalendar calendar = await CalendarAsync(today, cancellationToken);
        PayPeriod period = calendar.Named(year, month);
        List<PayPeriod> earlier = ReviewPeriods.Before(calendar, period, CategoryTrends.EarlierPeriods);

        // The budgets page's figures for the same period
        BudgetMonthOverview budgets = await _budgetsService.GetMonthAsync(year, month, cancellationToken);

        Dictionary<DateOnly, SpentInTimePeriodReportMonthlyBreakdown> money =
            await MoneyByPeriodAsync(earlier[AveragePeriods - 1].Start, period.End, timeZone, cancellationToken);

        List<CategoryTrend> trends = await TrendsAsync(period, earlier, timeZone, cancellationToken);

        List<Transaction> spending = await _transactionsService
            .GetAllTransactionsAsync(ReviewPeriods.Between(period.Start, period.End, timeZone), cancellationToken)
            .Where(ReviewFigures.IsSpending)
            .ToListAsync(cancellationToken);

        DateOnly last = Earliest(period.End, today);

        NetWorthHistory netWorth = await _netWorthService.GetNetWorthAsync(period.Start.AddDays(-1),
            cancellationToken);

        return new MonthlyReview
        {
            Month = new DateOnly(year, month, 1),
            Start = period.Start,
            End = period.End,
            FromPayDay = calendar.FollowsPay,
            IsCurrent = period.Contains(today),
            HasNext = period.End < today,
            MoneyIn = InOf(money, period),
            MoneyOut = OutOf(money, period),
            PreviousIn = InOf(money, earlier[0]),
            PreviousOut = OutOf(money, earlier[0]),
            AverageIn = Pennies(earlier.Take(AveragePeriods).Average(x => InOf(money, x))),
            AverageOut = Pennies(earlier.Take(AveragePeriods).Average(x => OutOf(money, x))),
            WorthALook = [.. WorthALook.Pick(trends).Select(ToHighlight)],
            Budgets = [.. budgets.Budgets.Where(static x => !x.CoversNothing).Select(ToReview)],
            BudgetsLeft = budgets.Budgets.Where(static x => !x.CoversNothing).Sum(static x => x.Available - x.Spent),
            OneOffBudgets = await OneOffsEndedAsync(period.Start, period.End, cancellationToken),
            Goals = await GoalsAsync(period, last, cancellationToken),
            Debts = await DebtsAsync(period, timeZone, cancellationToken),
            NetWorthStart = ReviewFigures.NetWorthAt(netWorth.Points, period.Start.AddDays(-1)),
            NetWorthEnd = ReviewFigures.NetWorthAt(netWorth.Points, last),
            Bills = await BillChangesAsync(period, cancellationToken),
            Biggest =
            [
                .. spending.OrderBy(static x => x.Amount).Take(ReviewFigures.BiggestCount).Select(ToReview)
            ],
            Untagged = ReviewFigures.Untagged(spending),
            Payday = await PaydayAsync(period, cancellationToken)
        };
    }

    /// <inheritdoc/>
    public async Task<YearInReview> GetYearAsync(int year, bool taxYear, CancellationToken cancellationToken)
    {
        DateOnly today = _timeProvider.Today;
        TimeZoneInfo timeZone = _timeProvider.LocalTimeZone;
        ReviewYear range = ReviewYear.Starting(year, taxYear);
        DateOnly last = Earliest(range.End, today);
        FilterTransactions inYear = ReviewPeriods.Between(range.Start, range.End, timeZone);

        List<ReviewMonthTotal> months = await MonthTotalsAsync(range, inYear, cancellationToken);

        List<ReviewCategory> categories = await _reportService.GetCategoryBreakdownReportAsync(inYear,
                cancellationToken)
            .Where(static x => x.TotalOut < 0)
            .OrderBy(static x => x.TotalOut)
            .Take(ReviewFigures.BiggestCategoryCount)
            .Select(static x => new ReviewCategory { Category = x.Category, Spent = -x.TotalOut })
            .ToListAsync(cancellationToken);

        NetWorthHistory netWorth = await _netWorthService.GetNetWorthAsync(range.Start.AddDays(-1),
            cancellationToken);

        return new YearInReview
        {
            Start = range.Start,
            End = range.End,
            IsTaxYear = range.IsTaxYear,
            IsCurrent = range.Contains(today),
            MoneyIn = months.Sum(static x => x.MoneyIn),
            MoneyOut = months.Sum(static x => x.MoneyOut),
            Months = months,
            BiggestCategories = categories,
            BiggestMonth = BiggestMonth(months),
            Subscriptions = await SubscriptionsAsync(inYear, cancellationToken),
            NetWorth = NetWorthByMonth(netWorth, months, last),
            GoalsReached = await GoalsReachedAsync(range, last, cancellationToken),
            DebtsCleared = await DebtsClearedAsync(range, timeZone, cancellationToken),
            OneOffBudgets = await OneOffsEndedAsync(range.Start, range.End, cancellationToken),
            Inflation = await InflationAsync(inYear, cancellationToken),
            AssetCosts = await AssetCostsAsync(range.Start, range.End, timeZone, cancellationToken)
        };
    }

    /// <summary>
    /// What each asset the user sees cost to own from <paramref name="first"/> to <paramref name="last"/>, the most
    /// first, leaving out those that cost nothing.
    /// </summary>
    /// <param name="first">The first day.</param>
    /// <param name="last">The last day.</param>
    /// <param name="timeZone">Where the user is.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<ReviewAssetCost>> AssetCostsAsync(DateOnly first, DateOnly last, TimeZoneInfo timeZone,
        CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        List<VisibleItem<Asset>> assets = await SharedAssets.ForAsync(context, UserId, justMe: false,
            cancellationToken);

        List<AssetCostPayment> costs = await AssetCosts.LoadAsync(context, [.. assets.Select(static x => x.Item.Id)],
            cancellationToken);

        ILookup<Guid, AssetCostPayment> byAsset = costs.ToLookup(static x => x.AssetId);

        List<ReviewAssetCost> found = [];

        foreach (VisibleItem<Asset> asset in assets)
        {
            decimal total = AssetCosts.TotalBetween(byAsset[asset.Item.Id], first, last, timeZone);

            if (total != 0)
            {
                found.Add(new ReviewAssetCost { AssetId = asset.Item.Id, Name = asset.Item.Name, Total = total });
            }
        }

        return found
            .OrderByDescending(static x => x.Total)
            .ThenBy(static x => x.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// How what the user pays changed against the year before, null when there's no year to compare with.
    /// </summary>
    /// <param name="inYear">The year's dates.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<ReviewInflation?> InflationAsync(FilterTransactions inYear, CancellationToken cancellationToken)
    {
        InflationReport inflation = await _reportService.GetInflationAsync(inYear, cancellationToken);

        if (!inflation.CanCompare)
        {
            return null;
        }

        return new ReviewInflation
        {
            BillsPercent = inflation.Bills?.ChangePercent, PlacesPercent = inflation.Places?.ChangePercent
        };
    }

    /// <summary>
    /// The user's pay calendar.
    /// </summary>
    /// <param name="today">Today where the user is.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<PayCalendar> CalendarAsync(DateOnly today, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        return await PayCalendars.ForUserAsync(context, UserId, today, cancellationToken);
    }

    /// <summary>
    /// The money in and out of each period from <paramref name="first"/> to <paramref name="last"/>, by the day each
    /// period starts.
    /// </summary>
    private async Task<Dictionary<DateOnly, SpentInTimePeriodReportMonthlyBreakdown>> MoneyByPeriodAsync(
        DateOnly first, DateOnly last, TimeZoneInfo timeZone, CancellationToken cancellationToken)
    {
        List<SpentInTimePeriodReport> reports = await _reportService
            .GetSpentInTimePeriodReportAsync(ReviewPeriods.Between(first, last, timeZone), cancellationToken)
            .ToListAsync(cancellationToken);

        return reports
            .SelectMany(static x => x.YearlyBreakdown)
            .SelectMany(static x => x.MonthlyBreakdown)
            .GroupBy(static x => x.Start)
            .ToDictionary(static x => x.Key, static x => x.First());
    }

    /// <summary>
    /// Each category's spending in <paramref name="period"/> against its average over <paramref name="earlier"/>.
    /// </summary>
    private async Task<List<CategoryTrend>> TrendsAsync(PayPeriod period, List<PayPeriod> earlier,
        TimeZoneInfo timeZone, CancellationToken cancellationToken)
    {
        List<SpentInCategoryReport> categories = await _reportService
            .GetCategoryBreakdownReportAsync(ReviewPeriods.Between(earlier[^1].Start, period.End, timeZone),
                cancellationToken)
            .ToListAsync(cancellationToken);

        Dictionary<string, decimal> thisPeriod = SpentIn(categories, period);
        List<IReadOnlyDictionary<string, decimal>> before = [.. earlier.Select(x => SpentIn(categories, x))];

        return [.. CategoryTrends.From(thisPeriod, before)];
    }

    /// <summary>
    /// What was spent on each category in <paramref name="period"/>, as amounts above 0.
    /// </summary>
    private static Dictionary<string, decimal> SpentIn(List<SpentInCategoryReport> categories, PayPeriod period)
    {
        Dictionary<string, decimal> spent = [];

        foreach (SpentInCategoryReport category in categories)
        {
            decimal amount = -category.YearlyBreakdown
                .SelectMany(static x => x.MonthlyBreakdown)
                .Where(x => x.Start == period.Start)
                .Sum(static x => x.TotalOut);

            if (amount > 0)
            {
                spent[category.Category] = amount;
            }
        }

        return spent;
    }

    /// <summary>
    /// The one-off budgets whose last day was from <paramref name="first"/> to <paramref name="last"/> and is over, the
    /// first to end first.
    /// </summary>
    private async Task<List<ReviewOneOffBudget>> OneOffsEndedAsync(DateOnly first, DateOnly last,
        CancellationToken cancellationToken)
    {
        List<OneOffBudgetStatus> oneOffs = await _budgetsService.GetOneOffStatusesAsync(cancellationToken);

        return
        [
            .. oneOffs
                .Where(static x => x.State == OneOffBudgetState.Ended && !x.CoversNothing)
                .Where(x => IsBetween(x.EndsOn, first, last))
                .OrderBy(static x => x.EndsOn)
                .ThenBy(static x => x.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(ToReview)
        ];
    }

    /// <summary>
    /// What each savings goal did in <paramref name="period"/>, up to <paramref name="last"/>.
    /// </summary>
    private async Task<List<ReviewGoal>> GoalsAsync(PayPeriod period, DateOnly last,
        CancellationToken cancellationToken)
    {
        List<ReviewGoal> goals = [];

        await foreach (SavingsGoal goal in _savingsGoalsService.GetSavingsGoalsAsync(cancellationToken))
        {
            List<BalancePoint> history = await _savingsGoalsService.GetSavingsGoalHistoryAsync(goal.Id,
                cancellationToken);

            decimal before = ReviewFigures.AmountAt(history, period.Start.AddDays(-1)) ?? 0;
            decimal after = ReviewFigures.AmountAt(history, last) ?? goal.Saved;

            goals.Add(new ReviewGoal
            {
                SavingsGoalId = goal.Id,
                Name = goal.Name,
                PutIn = after - before,
                Saved = after,
                Target = goal.Target,
                Reached = goal.Target > 0 && before < goal.Target && after >= goal.Target
            });
        }

        return [.. goals.OrderByDescending(static x => x.PutIn).ThenBy(static x => x.Name)];
    }

    /// <summary>
    /// What was paid off each debt in <paramref name="period"/>, those paid off before it left out.
    /// </summary>
    private async Task<List<ReviewDebt>> DebtsAsync(PayPeriod period, TimeZoneInfo timeZone,
        CancellationToken cancellationToken)
    {
        List<ReviewDebt> debts = [];

        await foreach (Debt debt in _debtsService.GetDebtsAsync(cancellationToken))
        {
            decimal paid = await PaidOffAsync(debt.Id, period.Start, period.End, timeZone, cancellationToken);

            if (paid == 0 && debt.Owed <= 0)
            {
                continue;
            }

            debts.Add(new ReviewDebt
            {
                DebtId = debt.Id, Name = debt.Name, Paid = paid, Owed = debt.Owed, Cleared = debt.Owed <= 0
            });
        }

        return [.. debts.OrderByDescending(static x => x.Paid).ThenBy(static x => x.Name)];
    }

    /// <summary>
    /// What was paid off a debt from <paramref name="first"/> to <paramref name="last"/>.
    /// </summary>
    private async Task<decimal> PaidOffAsync(Guid debtId, DateOnly first, DateOnly last, TimeZoneInfo timeZone,
        CancellationToken cancellationToken)
    {
        DebtDetail detail = await _debtsService.GetDebtAsync(debtId, cancellationToken);

        return detail.Payments
            .Where(x => IsBetween(LocalDay(x.PaidAt, timeZone), first, last))
            .Sum(static x => x.Amount);
    }

    /// <summary>
    /// The bills that started, changed price or ended in <paramref name="period"/>, in the order they did.
    /// </summary>
    private async Task<List<ReviewBillChange>> BillChangesAsync(PayPeriod period,
        CancellationToken cancellationToken)
    {
        List<ReviewBillChange> changes = [];

        await foreach (Bill bill in _billsService.GetBillsAsync(cancellationToken))
        {
            if (period.Contains(bill.StartsOn))
            {
                changes.Add(Change(bill, ReviewBillChangeKind.Started, bill.StartsOn, bill.ExpectedAmount));
            }

            foreach (BillPriceChange price in bill.PriceChanges.Where(x => period.Contains(x.On)))
            {
                changes.Add(Change(bill, ReviewBillChangeKind.PriceChanged, price.On, price.To, price.From));
            }

            if (bill.EndedOn is { } ended && period.Contains(ended))
            {
                changes.Add(Change(bill, ReviewBillChangeKind.Ended, ended, bill.ExpectedAmount));
            }
        }

        return [.. changes.OrderBy(static x => x.On).ThenBy(static x => x.Name)];
    }

    /// <summary>
    /// A change to a bill.
    /// </summary>
    private static ReviewBillChange Change(Bill bill, ReviewBillChangeKind kind, DateOnly on, decimal amount,
        decimal? from = null) =>
        new() { BillId = bill.Id, Name = bill.Name, Kind = kind, On = on, Amount = amount, From = from };

    /// <summary>
    /// The payday allocation's lines for the payday that started <paramref name="period"/>, empty without one.
    /// </summary>
    private async Task<List<ReviewPaydayLine>> PaydayAsync(PayPeriod period, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        PaydayAllocationMonth? record = await context.PaydayAllocationMonths.OwnedBy(UserId).AsNoTracking()
            .Where(x => x.PayDay >= period.Start && x.PayDay <= period.End)
            .OrderBy(static x => x.PayDay)
            .FirstOrDefaultAsync(cancellationToken);

        if (record is null)
        {
            return [];
        }

        return
        [
            .. record.Lines.Select(static x => new ReviewPaydayLine
            {
                Kind = (ContractLineKind)x.Kind,
                Name = x.Name,
                Given = x.Given,
                Progress = (ContractProgress)x.Progress
            })
        ];
    }

    /// <summary>
    /// Each month of <paramref name="range"/> with its money in and out, the months still to come left out.
    /// </summary>
    private async Task<List<ReviewMonthTotal>> MonthTotalsAsync(ReviewYear range, FilterTransactions inYear,
        CancellationToken cancellationToken)
    {
        List<SpentInTimePeriodReportDailyBreakdown> days = await _reportService
            .GetSpentInTimePeriodReportAsync(inYear, cancellationToken)
            .SelectMany(static x => x.YearlyBreakdown.ToAsyncEnumerable())
            .SelectMany(static x => x.MonthlyBreakdown.ToAsyncEnumerable())
            .SelectMany(static x => x.DailyBreakdown.ToAsyncEnumerable())
            .ToListAsync(cancellationToken);

        DateOnly today = _timeProvider.Today;
        List<ReviewMonthTotal> months = [];

        for (DateOnly month = new(range.Start.Year, range.Start.Month, 1);
             month <= range.End && month <= today;
             month = month.AddMonths(1))
        {
            DateOnly first = month;

            List<SpentInTimePeriodReportDailyBreakdown> inMonth =
                [.. days.Where(x => x.Date.Year == first.Year && x.Date.Month == first.Month)];

            months.Add(new ReviewMonthTotal
            {
                Month = month,
                MoneyIn = inMonth.Sum(static x => x.TotalIn),
                MoneyOut = -inMonth.Sum(static x => x.TotalOut)
            });
        }

        return months;
    }

    /// <summary>
    /// The month most was spent in, null without spending.
    /// </summary>
    private static DateOnly? BiggestMonth(List<ReviewMonthTotal> months)
    {
        ReviewMonthTotal? biggest = months.Where(static x => x.MoneyOut > 0).MaxBy(static x => x.MoneyOut);

        return biggest?.Month;
    }

    /// <summary>
    /// What was paid on subscriptions in the year, bills paid by card or added by hand.
    /// </summary>
    private async Task<decimal> SubscriptionsAsync(FilterTransactions inYear, CancellationToken cancellationToken)
    {
        List<Guid> subscriptions = await _billsService.GetBillsAsync(cancellationToken)
            .Where(static x => x.Source is BillSource.Detected or BillSource.Manual)
            .Select(static x => x.Id)
            .ToListAsync(cancellationToken);

        if (subscriptions.Count == 0)
        {
            return 0;
        }

        FilterTransactions paid = new() { FromDate = inYear.FromDate, ToDate = inYear.ToDate, BillIds = subscriptions };

        List<Transaction> payments = await _transactionsService.GetAllTransactionsAsync(paid, cancellationToken)
            .Where(static x => decimal.IsNegative(x.Amount) &&
                               AppCurrency.IsApps(x.Currency, CultureInfo.CurrentCulture))
            .ToListAsync(cancellationToken);

        return -payments.Sum(static x => x.Amount);
    }

    /// <summary>
    /// Net worth at the end of each month, up to <paramref name="last"/>, those without history left out.
    /// </summary>
    private static List<ReviewNetWorthPoint> NetWorthByMonth(NetWorthHistory netWorth, List<ReviewMonthTotal> months,
        DateOnly last)
    {
        List<ReviewNetWorthPoint> points = [];

        foreach (ReviewMonthTotal month in months)
        {
            DateOnly end = Earliest(month.Month.AddMonths(1).AddDays(-1), last);

            if (ReviewFigures.NetWorthAt(netWorth.Points, end) is { } value)
            {
                points.Add(new ReviewNetWorthPoint { Date = end, NetWorth = value });
            }
        }

        return points;
    }

    /// <summary>
    /// The names of the savings goals that reached their target in <paramref name="range"/>.
    /// </summary>
    private async Task<List<string>> GoalsReachedAsync(ReviewYear range, DateOnly last,
        CancellationToken cancellationToken)
    {
        List<string> reached = [];

        await foreach (SavingsGoal goal in _savingsGoalsService.GetSavingsGoalsAsync(cancellationToken))
        {
            if (goal.Target <= 0)
            {
                continue;
            }

            List<BalancePoint> history = await _savingsGoalsService.GetSavingsGoalHistoryAsync(goal.Id,
                cancellationToken);

            decimal before = ReviewFigures.AmountAt(history, range.Start.AddDays(-1)) ?? 0;
            decimal after = ReviewFigures.AmountAt(history, last) ?? goal.Saved;

            if (before < goal.Target && after >= goal.Target)
            {
                reached.Add(goal.Name);
            }
        }

        return reached;
    }

    /// <summary>
    /// The names of the debts paid off in <paramref name="range"/>, those with their last payment in it.
    /// </summary>
    private async Task<List<string>> DebtsClearedAsync(ReviewYear range, TimeZoneInfo timeZone,
        CancellationToken cancellationToken)
    {
        List<string> cleared = [];

        await foreach (Debt debt in _debtsService.GetDebtsAsync(cancellationToken))
        {
            if (debt.Owed > 0)
            {
                continue;
            }

            DebtDetail detail = await _debtsService.GetDebtAsync(debt.Id, cancellationToken);
            DateTime? lastPaid = detail.Payments.Select(static x => (DateTime?)x.PaidAt).Max();

            if (lastPaid is { } paidAt && range.Contains(LocalDay(paidAt, timeZone)))
            {
                cleared.Add(debt.Name);
            }
        }

        return cleared;
    }

    /// <summary>
    /// What a review shows of a budget.
    /// </summary>
    private static ReviewBudget ToReview(BudgetStatus budget) => new()
    {
        BudgetId = budget.BudgetId,
        Name = budget.Name,
        Available = budget.Available,
        Spent = budget.Spent,
        Left = budget.Available - budget.Spent,
        CarriedIn = budget.CarriedIn
    };

    /// <summary>
    /// What a review shows of a one-off budget.
    /// </summary>
    private static ReviewOneOffBudget ToReview(OneOffBudgetStatus oneOff) => new()
    {
        BudgetId = oneOff.BudgetId,
        Name = oneOff.Name,
        StartsOn = oneOff.StartsOn,
        EndsOn = oneOff.EndsOn,
        Total = oneOff.Total,
        Spent = oneOff.Spent,
        Left = oneOff.Remaining
    };

    /// <summary>
    /// What a review shows of a transaction.
    /// </summary>
    private static ReviewTransaction ToReview(Transaction transaction) => new()
    {
        TransactionId = transaction.TransactionId,
        Description = transaction.Description,
        Amount = -transaction.Amount,
        On = transaction.TransactionTime,
        AccountName = transaction.AccountName
    };

    /// <summary>
    /// What a review shows of a category's trend.
    /// </summary>
    private static ReviewHighlight ToHighlight(CategoryTrend trend) => new()
    {
        Category = trend.Category,
        ThisPeriod = trend.ThisPeriod,
        Average = trend.Average,
        ChangePercent = trend.ChangePercent
    };

    /// <summary>
    /// The money in of <paramref name="period"/>, 0 without any.
    /// </summary>
    private static decimal InOf(Dictionary<DateOnly, SpentInTimePeriodReportMonthlyBreakdown> money,
        PayPeriod period) => money.GetValueOrDefault(period.Start)?.TotalIn ?? 0;

    /// <summary>
    /// The money out of <paramref name="period"/>, above 0, 0 without any.
    /// </summary>
    private static decimal OutOf(Dictionary<DateOnly, SpentInTimePeriodReportMonthlyBreakdown> money,
        PayPeriod period) => -(money.GetValueOrDefault(period.Start)?.TotalOut ?? 0);

    /// <summary>
    /// The day <paramref name="utc"/> falls on where the user is.
    /// </summary>
    private static DateOnly LocalDay(DateTime utc, TimeZoneInfo timeZone) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), timeZone));

    /// <summary>
    /// Whether <paramref name="day"/> is from <paramref name="first"/> to <paramref name="last"/>.
    /// </summary>
    private static bool IsBetween(DateOnly day, DateOnly first, DateOnly last) => day >= first && day <= last;

    /// <summary>
    /// The earlier of two days.
    /// </summary>
    private static DateOnly Earliest(DateOnly one, DateOnly other) => one < other ? one : other;

    /// <summary>
    /// Rounded to the penny, halves away from zero.
    /// </summary>
    private static decimal Pennies(decimal amount) => Math.Round(amount, 2, MidpointRounding.AwayFromZero);
}
