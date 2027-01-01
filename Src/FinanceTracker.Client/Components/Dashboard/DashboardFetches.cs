using FinanceTracker.Client.Components.Transactions;
using FinanceTracker.Contracts.Dashboard;
using FinanceTracker.Contracts.Reports.SpentInTimePeriod;
using FinanceTracker.Contracts.SavedViews;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Client.Components.Dashboard;

/// <summary>
/// The dashboard's parts that take more than one call to load, its totals, pinned views and chart transactions.
/// </summary>
public static class DashboardFetches
{
    /// <summary>
    /// The most transactions the charts load.
    /// </summary>
    private const int MaxTransactionsForCharts = 5000;

    /// <summary>
    /// Money in and out over the range, and its change against what <see cref="DashboardRange.ComparedWith"/> gives.
    /// </summary>
    /// <param name="dashboardService">Where the totals come from.</param>
    /// <param name="range">The dates.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<Func<DashboardData, DashboardData>> TotalsAsync(IDashboardService dashboardService,
        DashboardRange range, CancellationToken cancellationToken)
    {
        (DateTime previousFrom, DateTime previousTo) = range.ComparedWith();

        Task<SpentInTimePeriod> currentTask =
            dashboardService.GetSpentInTimePeriod(range.From, range.To, cancellationToken);

        Task<SpentInTimePeriod> previousTask =
            dashboardService.GetSpentInTimePeriod(previousFrom, previousTo, cancellationToken);

        SpentInTimePeriod current = await currentTask;
        SpentInTimePeriod previous = await previousTask;

        decimal? trendIn = TrendPercentage(current.TotalIn, previous.TotalIn);
        decimal? trendOut = TrendPercentage(Math.Abs(current.TotalOut), Math.Abs(previous.TotalOut));

        return data => data with { Spent = current, TrendIn = trendIn, TrendOut = trendOut };
    }

    /// <summary>
    /// The saved views the user pinned, each with what its filters match over its own dates.
    /// </summary>
    /// <param name="savedViewsService">Where the views come from.</param>
    /// <param name="reportService">Where what each matches comes from.</param>
    /// <param name="timeProvider">Today and the user's time zone, for each view's dates.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<List<PinnedViewTotals>> PinnedViewsAsync(ISavedViewsService savedViewsService,
        IReportService reportService, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        List<SavedView> views = await savedViewsService.GetSavedViewsAsync(cancellationToken);

        PinnedViewTotals[] pinned = await Task.WhenAll(views
            .Where(static x => x.IsPinned)
            .Select(view => PinnedViewAsync(reportService, timeProvider, view, cancellationToken)));

        return pinned.ToList();
    }

    /// <summary>
    /// Loads the range's transactions for the charts, noting when there were too many.
    /// </summary>
    /// <param name="transactionsService">Where the transactions come from.</param>
    /// <param name="fromDate">The range's start.</param>
    /// <param name="toDate">The range's end.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<(List<Transaction> Transactions, string? ChartNote)> ChartTransactionsAsync(
        ITransactionsService transactionsService, DateTime fromDate, DateTime toDate,
        CancellationToken cancellationToken)
    {
        FilterTransactions request = new()
        {
            FromDate = fromDate.ToUniversalTime(),
            ToDate = toDate.ToUniversalTime(),
            AccountIds = [],
            ProviderIds = [],
            Categories = [],
            Types = [],
            Tags = []
        };

        List<Transaction> transactions = new(512);

        await foreach (Transaction tx in transactionsService.GetAllTransactionsAsync(request, cancellationToken))
        {
            // Charted as income and spending, like the server's totals
            if (!tx.CountsAsIncomeOrSpending)
            {
                continue;
            }

            transactions.Add(tx);

            if (transactions.Count >= MaxTransactionsForCharts)
            {
                return (transactions,
                    $"Charting limited to the first {MaxTransactionsForCharts:n0} transactions in the selected range.");
            }
        }

        return (transactions, null);
    }

    /// <summary>
    /// What a pinned view's filters match.
    /// </summary>
    /// <param name="reportService">Where what it matches comes from.</param>
    /// <param name="timeProvider">Today and the user's time zone, for the view's dates.</param>
    /// <param name="view">The view.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<PinnedViewTotals> PinnedViewAsync(IReportService reportService,
        TimeProvider timeProvider, SavedView view, CancellationToken cancellationToken)
    {
        DateTime today = timeProvider.GetLocalNow().DateTime;
        ActiveTransactionFilters filters = ActiveTransactionFilters.From(TransactionFilterLink.Read(view.Link), today);
        FilterTransactions request = filters.ToRequest(timeProvider.LocalTimeZone);
        decimal moneyIn = 0;
        decimal moneyOut = 0;
        int count = 0;

        await foreach (SpentInTimePeriodReport report in reportService.GetSpentInTimePeriodReportAsync(request,
                           cancellationToken))
        {
            moneyIn += report.TotalIn;
            moneyOut += report.TotalOut;
            count += report.TotalTransactions;
        }

        return new PinnedViewTotals
        {
            Id = view.Id,
            Name = view.Name,
            SharedBy = view.SharedBy,
            Href = $"Transactions?view={view.Id}{view.Link}",
            Dates = DateRangeText.For(filters.DateRange, "Any time"),
            MoneyIn = moneyIn,
            MoneyOut = moneyOut,
            Count = count
        };
    }

    /// <summary>
    /// The change from <paramref name="previous"/> as a percentage, null when it was 0.
    /// </summary>
    /// <param name="current">This range's total.</param>
    /// <param name="previous">The previous range's total.</param>
    private static decimal? TrendPercentage(decimal current, decimal previous)
    {
        if (previous == 0)
        {
            return null;
        }

        return (current - previous) / Math.Abs(previous);
    }
}
