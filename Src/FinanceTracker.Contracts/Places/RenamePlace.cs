using System.ComponentModel;

namespace FinanceTracker.Contracts.Places;

/// <summary>
/// A new name for a place. Giving it another place's name merges the two.
/// </summary>
public class RenamePlace
{
    /// <summary>
    /// The longest a place's name can be.
    /// </summary>
    public const int MaxNameLength = 100;

    /// <summary>
    /// The place, by its name now.
    /// </summary>
    [Description("The place, by its name now")]
    public string Place { get; init; } = string.Empty;

    /// <summary>
    /// What to call it.
    /// </summary>
    [Description("What to call it, another place's name merges the two")]
    public string Name { get; init; } = string.Empty;
}
