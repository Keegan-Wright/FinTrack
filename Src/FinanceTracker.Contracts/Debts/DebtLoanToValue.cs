using System.ComponentModel;

namespace FinanceTracker.Contracts.Debts;

/// <summary>
/// What a mortgage owes as a percentage of its property's value, and how much more paying off reaches the next band
/// down. Lenders price deals by band, so a lower one can mean a better rate.
/// </summary>
public class DebtLoanToValue
{
    /// <summary>
    /// What's owed as a percentage of the property's value, to 2 places.
    /// </summary>
    [Description("What's owed as a percentage of the property's value")]
    public decimal Percent { get; init; }

    /// <summary>
    /// What the property's worth today.
    /// </summary>
    [Description("What the property is worth today")]
    public decimal PropertyValue { get; init; }

    /// <summary>
    /// The next band down as a percentage, e.g. 75, null when it's already in the lowest.
    /// </summary>
    [Description("The next loan to value band down, as a percentage, empty when in the lowest")]
    public int? NextBand { get; init; }

    /// <summary>
    /// How much more to pay off to reach <see cref="NextBand"/>, null with no band to reach.
    /// </summary>
    [Description("How much more to pay off to reach the next band down")]
    public decimal? ToNextBand { get; init; }
}
