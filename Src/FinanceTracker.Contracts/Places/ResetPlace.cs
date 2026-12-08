using System.ComponentModel;

namespace FinanceTracker.Contracts.Places;

/// <summary>
/// A place the bank names to go back to the bank's name, undoing a rename, or taking it out of a merge.
/// </summary>
public class ResetPlace
{
    /// <summary>
    /// The place's name from the bank's descriptions, one of <see cref="PlaceSummary.BankNames"/>.
    /// </summary>
    [Description("The place's name from the bank's descriptions")]
    public string BankName { get; init; } = string.Empty;
}
