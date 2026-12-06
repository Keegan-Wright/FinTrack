using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Infrastructure.Reports;

/// <summary>
/// Filters for a report that decides its own dates.
/// </summary>
internal static class ReportFilters
{
    /// <summary>
    /// <paramref name="filters"/> with their dates swapped for <paramref name="from"/> to <paramref name="to"/>.
    /// </summary>
    /// <param name="filters">The filters chosen.</param>
    /// <param name="from">The first moment, in UTC, null for no start.</param>
    /// <param name="to">The last moment, in UTC.</param>
    public static FilterTransactions Between(FilterTransactions filters, DateTime? from, DateTime to) => new()
    {
        AccountIds = filters.AccountIds,
        ProviderIds = filters.ProviderIds,
        Categories = filters.Categories,
        Types = filters.Types,
        SearchTerm = filters.SearchTerm,
        Tags = filters.Tags,
        BillIds = filters.BillIds,
        DebtIds = filters.DebtIds,
        SavingsGoalIds = filters.SavingsGoalIds,
        FromDate = from,
        ToDate = to
    };
}
