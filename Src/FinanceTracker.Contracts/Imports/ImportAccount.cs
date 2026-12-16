using System.ComponentModel;

namespace FinanceTracker.Contracts.Imports;

/// <summary>
/// One of the user's own accounts or cards that transactions can be imported into.
/// </summary>
public class ImportAccount
{
    /// <summary>
    /// Its id.
    /// </summary>
    [Description("The account's id")]
    public Guid Id { get; init; }

    /// <summary>
    /// Its name.
    /// </summary>
    [Description("The account's name")]
    public required string Name { get; init; }

    /// <summary>
    /// The bank it's with, as its connection is named.
    /// </summary>
    [Description("The bank it's with")]
    public required string Bank { get; init; }

    /// <summary>
    /// Whether it's a credit card.
    /// </summary>
    [Description("Whether it's a credit card")]
    public bool IsCard { get; init; }
}
