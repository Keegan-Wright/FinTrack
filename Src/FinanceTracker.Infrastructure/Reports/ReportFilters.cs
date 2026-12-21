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

    /// <summary>
    /// Only the accounts and banks chosen, for how far back their transactions go whatever else is filtered.
    /// </summary>
    /// <param name="filters">The filters chosen.</param>
    /// <param name="to">The last moment, in UTC.</param>
    public static FilterTransactions AccountsOnly(FilterTransactions filters, DateTime to) => new()
    {
        AccountIds = filters.AccountIds, ProviderIds = filters.ProviderIds, ToDate = to
    };

    /// <summary>
    /// Whether anything but the dates, accounts and banks is chosen.
    /// </summary>
    /// <param name="filters">The filters chosen.</param>
    public static bool PicksTransactions(FilterTransactions filters) =>
        !string.IsNullOrWhiteSpace(filters.SearchTerm) ||
        filters.Categories is { Count: > 0 } ||
        filters.Types is { Count: > 0 } ||
        filters.Tags is { Count: > 0 } ||
        filters.BillIds is { Count: > 0 } ||
        filters.DebtIds is { Count: > 0 } ||
        filters.SavingsGoalIds is { Count: > 0 };
}
