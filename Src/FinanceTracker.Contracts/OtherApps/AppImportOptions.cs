using System.ComponentModel;

namespace FinanceTracker.Contracts.OtherApps;

/// <summary>
/// What the user chose to bring over from another app's export.
/// </summary>
public class AppImportOptions
{
    /// <summary>
    /// The account or card each of the export's accounts goes into, in <see cref="AppImportPreview.Accounts"/>'
    /// order, null for one that's left out.
    /// </summary>
    [Description("The account each of the export's accounts goes into, in the preview's order, null to leave one out")]
    public List<Guid?> AccountIds { get; set; } = [];

    /// <summary>
    /// How the export's days are written, null to work it out.
    /// </summary>
    [Description("How the export's days are written, null to work it out")]
    public string? DateFormat { get; set; }

    /// <summary>
    /// Whether to bring transactions possibly here already too.
    /// </summary>
    [Description("Whether to bring transactions possibly here already too")]
    public bool IncludePossible { get; set; }

    /// <summary>
    /// Whether to bring its budgets.
    /// </summary>
    [Description("Whether to bring its budgets")]
    public bool IncludeBudgets { get; set; } = true;

    /// <summary>
    /// Whether to bring its rules.
    /// </summary>
    [Description("Whether to bring its rules")]
    public bool IncludeRules { get; set; } = true;
}
