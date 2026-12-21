using FinanceTracker.Contracts.Places;
using FinanceTracker.Contracts.Reports.Account;
using FinanceTracker.Contracts.Reports.Calendar;
using FinanceTracker.Contracts.Reports.Category;
using FinanceTracker.Contracts.Reports.Compare;
using FinanceTracker.Contracts.Reports.Groups;
using FinanceTracker.Contracts.Reports.Inflation;
using FinanceTracker.Contracts.Reports.SpentInTimePeriod;
using FinanceTracker.Contracts.Reports.Trends;
using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Contracts.Services;

/// <summary>
/// Spending reports over the signed in user's transactions, each broken down by year, month and day.
/// </summary>
/// <remarks>
/// Every report takes the same filters as the transactions page. Transfers between the user's own accounts or within
/// their household are left out, except from the account breakdown, which shows each account's own money in and out.
/// Filtered by tags, a split transaction adds only its parts with one of those tags.
/// </remarks>
public interface IReportService
{
    /// <summary>
    /// A single report covering every matching transaction, or nothing when no transactions match.
    /// </summary>
    IAsyncEnumerable<SpentInTimePeriodReport> GetSpentInTimePeriodReportAsync(FilterTransactions request,
        CancellationToken cancellationToken);

    /// <summary>
    /// One report per tag (provider classification or custom classification). A transaction with several tags
    /// counts towards each of them, a split one only with its parts that carry the tag.
    /// </summary>
    IAsyncEnumerable<SpentInCategoryReport> GetCategoryBreakdownReportAsync(FilterTransactions request,
        CancellationToken cancellationToken);

    /// <summary>
    /// One report per account that has matching transactions.
    /// </summary>
    IAsyncEnumerable<SpentInAccountReport> GetAccountBreakdownReportAsync(FilterTransactions request,
        CancellationToken cancellationToken);

    /// <summary>
    /// Money in, and what went on needs, wants and savings by the groups the tags are in, for each month, with the
    /// user's split. A transaction counts once. A split one counts each part by its tag, any other goes in the first
    /// of need, want and savings its tags are in. Transfers count only towards savings.
    /// </summary>
    Task<TagGroupReport> GetTagGroupReportAsync(FilterTransactions request, CancellationToken cancellationToken);

    /// <summary>
    /// Each category's spending in every month in the filters' dates, against its average over the months before
    /// each. Without a start they begin with the first transaction, without an end they stop at the month just ended.
    /// Validate the request with <see cref="Validation.TrendCategoriesValidator"/> first.
    /// </summary>
    Task<CategoryTrendsReport> GetCategoryTrendsAsync(TrendCategories request, CancellationToken cancellationToken);

    /// <summary>
    /// Spending by category in two months of the filters' dates side by side, which are worked out as for
    /// <see cref="GetCategoryTrendsAsync"/>. Validate the request with
    /// <see cref="Validation.CompareCategoriesValidator"/> first.
    /// </summary>
    Task<CategoryComparison> GetCategoryComparisonAsync(CompareCategories request,
        CancellationToken cancellationToken);

    /// <summary>
    /// Where the user spends. Each place, named from the bank's descriptions with the user's renames, with its visits,
    /// spending and spending each month in the filters' dates. Spending only, as on Trends.
    /// </summary>
    /// <param name="request">The filters, their dates say which months are covered.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<PlacesReport> GetPlacesAsync(FilterTransactions request, CancellationToken cancellationToken);

    /// <summary>
    /// What was spent each day in the filters' dates, for the calendar heatmap, with the paydays and the next one.
    /// Without a start it begins at the first transaction, without an end it runs to today. Spending only, as on
    /// Trends.
    /// </summary>
    /// <param name="request">The filters.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<SpendingCalendar> GetSpendingCalendarAsync(FilterTransactions request, CancellationToken cancellationToken);

    /// <summary>
    /// What the user pays in the filters' dates against the same dates a year earlier, for their bills, places and
    /// tags. Without dates, as many of the last full months as also have the same months a year earlier, up to 12.
    /// Nothing is compared when the transactions don't go back far enough.
    /// </summary>
    /// <param name="request">The filters.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<InflationReport> GetInflationAsync(FilterTransactions request, CancellationToken cancellationToken);
}
