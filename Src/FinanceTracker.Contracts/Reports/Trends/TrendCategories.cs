using System.ComponentModel;
using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Contracts.Reports.Trends;

/// <summary>
/// What to look for trends in, and how far back each month's average goes.
/// </summary>
public class TrendCategories
{
    /// <summary>
    /// The longest an average can go back.
    /// </summary>
    public const int MaxAverageMonths = 12;

    /// <summary>
    /// The filters, as on the transactions page. Their dates say which months are shown.
    /// </summary>
    [Description("Filters as on the transactions page, their dates say which months are shown")]
    public FilterTransactions Filters { get; init; } = new();

    /// <summary>
    /// How many months before each month its average is over, 1 to 12. Fewer at the start of the filters' dates, as
    /// months before them aren't counted.
    /// </summary>
    [Description("How many months before each month its average is over, 1 to 12")]
    public int AverageMonths { get; init; } = 3;
}
