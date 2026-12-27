using System.ComponentModel;

namespace FinanceTracker.Contracts.OtherApps;

/// <summary>
/// A rule another app's export brings over.
/// </summary>
public class AppImportRule
{
    /// <summary>
    /// Its name.
    /// </summary>
    [Description("The rule's name")]
    public required string Name { get; init; }

    /// <summary>
    /// The part of it that doesn't come over, null when it all does.
    /// </summary>
    [Description("The part of it that doesn't come over, null when it all does")]
    public string? Without { get; init; }
}
