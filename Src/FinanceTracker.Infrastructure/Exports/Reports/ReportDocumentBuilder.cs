using FinanceTracker.Contracts.Exports;
using FinanceTracker.Contracts.Places;
using FinanceTracker.Contracts.Reports;
using FinanceTracker.Contracts.Reports.Calendar;
using FinanceTracker.Contracts.Reports.Compare;
using FinanceTracker.Contracts.Reports.Groups;
using FinanceTracker.Contracts.Reports.Inflation;
using FinanceTracker.Contracts.Reports.Trends;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;

namespace FinanceTracker.Infrastructure.Exports.Reports;

/// <inheritdoc cref="IReportDocumentBuilder"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IReportDocumentBuilder>]
public sealed class ReportDocumentBuilder : IReportDocumentBuilder
{
    private readonly IReportService _reportService;
    private readonly ITransactionsService _transactionsService;
    private readonly IBillsService _billsService;
    private readonly IDebtsService _debtsService;
    private readonly ISavingsGoalsService _savingsGoalsService;
    private readonly TimeProvider _timeProvider;

    /// <param name="reportService">Gives the reports.</param>
    /// <param name="transactionsService">Gives the transactions.</param>
    /// <param name="billsService">Gives the bills.</param>
    /// <param name="debtsService">Gives the debts.</param>
    /// <param name="savingsGoalsService">Gives the savings goals.</param>
    /// <param name="timeProvider">The clock.</param>
    public ReportDocumentBuilder(IReportService reportService, ITransactionsService transactionsService,
        IBillsService billsService, IDebtsService debtsService, ISavingsGoalsService savingsGoalsService,
        TimeProvider timeProvider)
    {
        _reportService = reportService;
        _transactionsService = transactionsService;
        _billsService = billsService;
        _debtsService = debtsService;
        _savingsGoalsService = savingsGoalsService;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public async Task<ReportContent> BuildAsync(ExportReport report, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(report);

        FilterTransactions filters = report.Filters;

        ReportContent content = report.Breakdown switch
        {
            ReportBreakdown.Trends => await TrendsAsync(report, cancellationToken),
            ReportBreakdown.Compare => await ComparisonAsync(report, cancellationToken),
            ReportBreakdown.NeedsAndWants => await GroupsAsync(filters, cancellationToken),
            ReportBreakdown.Places => await PlacesAsync(filters, cancellationToken),
            ReportBreakdown.Calendar => await CalendarAsync(filters, cancellationToken),
            ReportBreakdown.Inflation => await InflationAsync(filters, cancellationToken),
            _ => await BreakdownAsync(report.Breakdown, filters, cancellationToken)
        };

        return new ReportContent
        {
            Breakdown = report.Breakdown,
            Subjects = content.Subjects,
            Trends = content.Trends,
            Comparison = content.Comparison,
            Groups = content.Groups,
            Places = content.Places,
            Calendar = content.Calendar,
            Inflation = content.Inflation,
            From = content.From ?? Day(filters.FromDate),
            To = content.To ?? Day(filters.ToDate),
            Filters = await DescribeAsync(filters, cancellationToken),
            MadeOn = _timeProvider.Today
        };
    }

    /// <summary>
    /// Over time, by account or by tag, the lines with transactions, most money out first.
    /// </summary>
    /// <param name="breakdown">What it's broken down by.</param>
    /// <param name="filters">The filters chosen.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<ReportContent> BreakdownAsync(ReportBreakdown breakdown, FilterTransactions filters,
        CancellationToken cancellationToken)
    {
        List<ReportRow> subjects = await SubjectsAsync(breakdown, filters, cancellationToken);

        return Partial(breakdown) with
        {
            Subjects = subjects
                .Where(static x => x.TotalTransactions > 0)
                .OrderBy(static x => x.TotalOut)
                .ToList()
        };
    }

    /// <summary>
    /// The trends with the average the page has, covering the months they show.
    /// </summary>
    /// <param name="report">The filters and the months the average is over.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<ReportContent> TrendsAsync(ExportReport report, CancellationToken cancellationToken)
    {
        CategoryTrendsReport trends = await _reportService.GetCategoryTrendsAsync(
            new TrendCategories { Filters = report.Filters, AverageMonths = report.AverageMonths }, cancellationToken);

        return Covering(Partial(ReportBreakdown.Trends) with { Trends = trends }, trends.Months);
    }

    /// <summary>
    /// The two months the page has side by side, covering the months they're chosen from.
    /// </summary>
    /// <param name="report">The filters and the two months.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<ReportContent> ComparisonAsync(ExportReport report, CancellationToken cancellationToken)
    {
        CategoryComparison comparison = await _reportService.GetCategoryComparisonAsync(new CompareCategories
        {
            Filters = report.Filters,
            Month = report.Month,
            AgainstMonth = report.AgainstMonth
        }, cancellationToken);

        return Covering(Partial(ReportBreakdown.Compare) with { Comparison = comparison }, comparison.Months);
    }

    /// <summary>
    /// Needs, wants and savings, covering the months they show.
    /// </summary>
    /// <param name="filters">The filters chosen.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<ReportContent> GroupsAsync(FilterTransactions filters, CancellationToken cancellationToken)
    {
        TagGroupReport groups = await _reportService.GetTagGroupReportAsync(filters, cancellationToken);
        ReportContent content = Partial(ReportBreakdown.NeedsAndWants) with { Groups = groups };

        if (groups.Months.Count == 0)
        {
            return content;
        }

        return content with { From = groups.Months[0].Start, To = groups.Months[^1].End };
    }

    /// <summary>
    /// Where the money was spent, covering the months it shows.
    /// </summary>
    /// <param name="filters">The filters chosen.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<ReportContent> PlacesAsync(FilterTransactions filters, CancellationToken cancellationToken)
    {
        PlacesReport places = await _reportService.GetPlacesAsync(filters, cancellationToken);

        return Covering(Partial(ReportBreakdown.Places) with { Places = places }, places.Months);
    }

    /// <summary>
    /// Spending by day, covering the days it shows.
    /// </summary>
    /// <param name="filters">The filters chosen.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<ReportContent> CalendarAsync(FilterTransactions filters, CancellationToken cancellationToken)
    {
        SpendingCalendar calendar = await _reportService.GetSpendingCalendarAsync(filters, cancellationToken);

        return Partial(ReportBreakdown.Calendar) with { Calendar = calendar, From = calendar.From, To = calendar.To };
    }

    /// <summary>
    /// What the user pays against a year earlier, covering the dates looked at.
    /// </summary>
    /// <param name="filters">The filters chosen.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<ReportContent> InflationAsync(FilterTransactions filters, CancellationToken cancellationToken)
    {
        InflationReport inflation = await _reportService.GetInflationAsync(filters, cancellationToken);

        return Partial(ReportBreakdown.Inflation) with
        {
            Inflation = inflation, From = inflation.From, To = inflation.To
        };
    }

    /// <summary>
    /// The report's own part, before the filters are described and the day it's made is added.
    /// </summary>
    /// <param name="breakdown">Which report.</param>
    private static ReportContent Partial(ReportBreakdown breakdown) =>
        new() { Breakdown = breakdown, Filters = [], MadeOn = default };

    /// <summary>
    /// <paramref name="content"/> covering the first to the last of <paramref name="months"/>, as the views stop at
    /// the month just ended when no end date is chosen. Unchanged when there are none.
    /// </summary>
    /// <param name="content">The report's own part.</param>
    /// <param name="months">The months it shows.</param>
    private static ReportContent Covering(ReportContent content, IList<ReportPeriod> months)
    {
        if (months.Count == 0)
        {
            return content;
        }

        return content with { From = months[0].Start, To = months[^1].End };
    }

    /// <summary>
    /// The breakdown's lines, everything over time, or each account or tag.
    /// </summary>
    /// <param name="breakdown">What it's broken down by.</param>
    /// <param name="filters">The filters chosen.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<ReportRow>> SubjectsAsync(ReportBreakdown breakdown, FilterTransactions filters,
        CancellationToken cancellationToken)
    {
        if (breakdown == ReportBreakdown.ByAccount)
        {
            return await _reportService.GetAccountBreakdownReportAsync(filters, cancellationToken)
                .Select(static x => ReportRows.From(x))
                .ToListAsync(cancellationToken);
        }

        if (breakdown == ReportBreakdown.ByTag)
        {
            return await _reportService.GetCategoryBreakdownReportAsync(filters, cancellationToken)
                .Select(static x => ReportRows.From(x))
                .ToListAsync(cancellationToken);
        }

        return await _reportService.GetSpentInTimePeriodReportAsync(filters, cancellationToken)
            .Select(static x => ReportRows.From(x))
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Each filter chosen apart from the dates, by the names the filter bar shows, e.g. Accounts: Main, Savings.
    /// </summary>
    /// <param name="filters">The filters chosen.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<string>> DescribeAsync(FilterTransactions filters, CancellationToken cancellationToken)
    {
        List<string> described = [];

        if (filters.AccountIds is { Count: > 0 } accountIds)
        {
            List<string> names = await _transactionsService.GetAccountsForTransactionFiltersAsync(cancellationToken)
                .Where(x => accountIds.Contains(x.AccountId))
                .Select(static x => x.AccountName)
                .ToListAsync(cancellationToken);

            described.Add(Named("Accounts", names));
        }

        if (filters.ProviderIds is { Count: > 0 } providerIds)
        {
            List<string> names = await _transactionsService.GetProvidersForTransactionFiltersAsync(cancellationToken)
                .Where(x => providerIds.Contains(x.ProviderId))
                .Select(static x => x.ProviderName)
                .ToListAsync(cancellationToken);

            described.Add(Named("Banks", names));
        }

        if (filters.Tags is { Count: > 0 } tags)
        {
            described.Add(Named("Tags", tags));
        }

        if (filters.Categories is { Count: > 0 } categories)
        {
            described.Add(Named("Categories", categories));
        }

        if (filters.Types is { Count: > 0 } types)
        {
            described.Add(Named("Types", types));
        }

        if (filters.BillIds is { Count: > 0 } billIds)
        {
            List<string> names = await _billsService.GetBillsAsync(cancellationToken)
                .Where(x => billIds.Contains(x.Id))
                .Select(static x => x.Name)
                .ToListAsync(cancellationToken);

            described.Add(Named("Bills", names));
        }

        if (filters.DebtIds is { Count: > 0 } debtIds)
        {
            List<string> names = await _debtsService.GetDebtsAsync(cancellationToken)
                .Where(x => debtIds.Contains(x.Id))
                .Select(static x => x.Name)
                .ToListAsync(cancellationToken);

            described.Add(Named("Debts", names));
        }

        if (filters.SavingsGoalIds is { Count: > 0 } goalIds)
        {
            List<string> names = await _savingsGoalsService.GetSavingsGoalsAsync(cancellationToken)
                .Where(x => goalIds.Contains(x.Id))
                .Select(static x => x.Name)
                .ToListAsync(cancellationToken);

            described.Add(Named("Savings goals", names));
        }

        if (!string.IsNullOrWhiteSpace(filters.SearchTerm))
        {
            described.Add($"Description contains “{filters.SearchTerm.Trim()}”");
        }

        return described;
    }

    /// <summary>
    /// e.g. <c>Accounts: Main, Savings</c>.
    /// </summary>
    /// <param name="filter">The filter's name.</param>
    /// <param name="names">What's chosen in it.</param>
    private static string Named(string filter, IEnumerable<string> names) => $"{filter}: {string.Join(", ", names)}";

    /// <summary>
    /// The date's day, null for none.
    /// </summary>
    /// <param name="date">The date.</param>
    private static DateOnly? Day(DateTime? date)
    {
        if (date is null)
        {
            return null;
        }

        return DateOnly.FromDateTime(date.Value);
    }
}
