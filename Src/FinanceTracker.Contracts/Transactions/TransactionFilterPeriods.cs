namespace FinanceTracker.Contracts.Transactions;

/// <summary>
/// The dates relative to today a <see cref="TransactionFilterLink.Period"/> can name, so a saved view keeps moving
/// with the days.
/// </summary>
public static class TransactionFilterPeriods
{
    /// <summary>
    /// The last 30 days, up to today.
    /// </summary>
    public const string Last30Days = "last-30-days";

    /// <summary>
    /// This month, up to today.
    /// </summary>
    public const string ThisMonth = "this-month";

    /// <summary>
    /// The whole of last month.
    /// </summary>
    public const string LastMonth = "last-month";

    /// <summary>
    /// The last 3 months, up to today.
    /// </summary>
    public const string Last3Months = "last-3-months";

    /// <summary>
    /// This year, up to today.
    /// </summary>
    public const string ThisYear = "this-year";

    /// <summary>
    /// This tax year, up to today.
    /// </summary>
    public const string ThisTaxYear = "this-tax-year";

    /// <summary>
    /// The whole of last tax year.
    /// </summary>
    public const string LastTaxYear = "last-tax-year";

    /// <summary>
    /// Every period above.
    /// </summary>
    public static IReadOnlyList<string> All { get; } =
        [Last30Days, ThisMonth, LastMonth, Last3Months, ThisYear, ThisTaxYear, LastTaxYear];
}
