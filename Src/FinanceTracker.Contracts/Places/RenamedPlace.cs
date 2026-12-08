using System.ComponentModel;

namespace FinanceTracker.Contracts.Places;

/// <summary>
/// A place the user renamed, the bank's name for it and what they call it.
/// </summary>
public class RenamedPlace
{
    /// <summary>
    /// The place the bank names, by the letters and digits in its name, in capitals.
    /// </summary>
    [Description("The place the bank names, by the letters and digits in its name, in capitals")]
    public required string Place { get; init; }

    /// <summary>
    /// What the user calls it.
    /// </summary>
    [Description("What the user calls it")]
    public required string Name { get; init; }
}
