using System.ComponentModel;

namespace FinanceTracker.Contracts.OtherApps;

/// <summary>
/// What bringing another app's export over did.
/// </summary>
public class AppImportResult
{
    /// <summary>
    /// How many transactions came in.
    /// </summary>
    [Description("How many transactions came in")]
    public int Added { get; init; }

    /// <summary>
    /// How many already here got the export's tags, split or note.
    /// </summary>
    [Description("How many already here got the export's tags, split or note")]
    public int Tagged { get; init; }

    /// <summary>
    /// How many tags were made.
    /// </summary>
    [Description("How many tags were made")]
    public int Tags { get; init; }

    /// <summary>
    /// How many budgets were made.
    /// </summary>
    [Description("How many budgets were made")]
    public int Budgets { get; init; }

    /// <summary>
    /// How many rules were made.
    /// </summary>
    [Description("How many rules were made")]
    public int Rules { get; init; }
}
