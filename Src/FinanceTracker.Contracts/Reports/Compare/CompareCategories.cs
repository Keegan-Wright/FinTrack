using System.ComponentModel;
using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Contracts.Reports.Compare;

/// <summary>
/// Two months to compare spending by category in.
/// </summary>
public class CompareCategories
{
    /// <summary>
    /// The filters, as on the transactions page. Their dates say which months can be compared.
    /// </summary>
    [Description("Filters as on the transactions page, their dates say which months can be compared")]
    public FilterTransactions Filters { get; init; } = new();

    /// <summary>
    /// The month to look at, by its first day. Null, or outside the filters' dates, for the last month in them.
    /// </summary>
    [Description("The month to look at, by its first day, empty for the last in the filters' dates")]
    public DateOnly? Month { get; init; }

    /// <summary>
    /// The month to compare it with, by its first day. Null, or outside the filters' dates, for the one before
    /// <see cref="Month"/>.
    /// </summary>
    [Description("The month to compare with, by its first day, empty for the one before")]
    public DateOnly? AgainstMonth { get; init; }
}
