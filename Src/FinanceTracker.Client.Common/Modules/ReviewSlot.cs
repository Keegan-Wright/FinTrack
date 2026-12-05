namespace FinanceTracker.Client.Common.Modules;

/// <summary>
/// The parameters the review pages give a module's components in <see cref="ModuleSlots.Review"/>. A component there
/// takes all three.
/// </summary>
public static class ReviewSlot
{
    /// <summary>
    /// The year, an <see cref="int"/>, the year a tax year starts in for one.
    /// </summary>
    public const string Year = "Year";

    /// <summary>
    /// The month the period is named after, an <see cref="int"/> from 1 to 12, 0 for a year in review.
    /// </summary>
    public const string Month = "Month";

    /// <summary>
    /// Whether a year in review is the tax year, a <see cref="bool"/>, false for a month.
    /// </summary>
    public const string TaxYear = "TaxYear";
}
