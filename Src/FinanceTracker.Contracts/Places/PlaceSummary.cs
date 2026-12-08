using System.ComponentModel;

namespace FinanceTracker.Contracts.Places;

/// <summary>
/// One place on the <see cref="PlacesReport"/>, the spending there in the filters' dates.
/// </summary>
public class PlaceSummary
{
    /// <summary>
    /// What the user calls it, the name from the bank's descriptions unless they renamed it.
    /// </summary>
    [Description("The place's name, as the user calls it")]
    public required string Name { get; init; }

    /// <summary>
    /// How many payments were made there.
    /// </summary>
    [Description("How many payments were made there")]
    public int Visits { get; init; }

    /// <summary>
    /// The money spent there, 0 or more.
    /// </summary>
    [Description("The money spent there, 0 or more")]
    public decimal Spent { get; init; }

    /// <summary>
    /// The average payment, <see cref="Spent"/> over <see cref="Visits"/>.
    /// </summary>
    [Description("The average payment")]
    public decimal Average { get; init; }

    /// <summary>
    /// The day of the latest payment there, where the user is.
    /// </summary>
    [Description("The day of the latest payment there")]
    public DateOnly LastVisit { get; init; }

    /// <summary>
    /// The money spent there each month, lined up with <see cref="PlacesReport.Months"/>.
    /// </summary>
    [Description("The money spent there each month, lined up with the report's months")]
    public IList<decimal> Monthly { get; init; } = [];

    /// <summary>
    /// The names the bank's descriptions give it, more than one when the user merged places.
    /// </summary>
    [Description("The names the bank's descriptions give it, more than one when places were merged")]
    public IList<string> BankNames { get; init; } = [];

    /// <summary>
    /// Whether the user renamed it, or merged others into it.
    /// </summary>
    [Description("Whether the user renamed it or merged places into it")]
    public bool IsRenamed { get; init; }
}
