using System.ComponentModel;

namespace FinanceTracker.Contracts.OtherApps;

/// <summary>
/// One of the accounts in another app's export, and what would come into the account it goes into.
/// </summary>
public class AppImportAccount
{
    /// <summary>
    /// What the other app calls it.
    /// </summary>
    [Description("What the other app calls it")]
    public required string Name { get; init; }

    /// <summary>
    /// How many transactions the export has for it.
    /// </summary>
    [Description("How many transactions the export has for it")]
    public int TransactionCount { get; init; }

    /// <summary>
    /// The first day of its transactions, null when it has none.
    /// </summary>
    [Description("The first day of its transactions")]
    public DateOnly? From { get; init; }

    /// <summary>
    /// The last day of its transactions, null when it has none.
    /// </summary>
    [Description("The last day of its transactions")]
    public DateOnly? To { get; init; }

    /// <summary>
    /// The user's account or card it goes into, null when it's left out.
    /// </summary>
    [Description("The user's account or card it goes into, null when it's left out")]
    public Guid? AccountId { get; init; }

    /// <summary>
    /// How many are new to that account.
    /// </summary>
    [Description("How many are new to that account")]
    public int NewCount { get; set; }

    /// <summary>
    /// How many are already in that account.
    /// </summary>
    [Description("How many are already in that account")]
    public int AlreadyHereCount { get; set; }

    /// <summary>
    /// How many might already be in that account.
    /// </summary>
    [Description("How many might already be in that account")]
    public int PossiblyHereCount { get; set; }

    /// <summary>
    /// How many of those already there would get the export's tags, split or note.
    /// </summary>
    [Description("How many of those already there would get the export's tags, split or note")]
    public int TaggedCount { get; set; }

    /// <summary>
    /// A currency its transactions are in that isn't that account's, null when they're all in the account's or the
    /// export doesn't say.
    /// </summary>
    [Description("A currency its transactions are in that isn't that account's, null for none")]
    public string? OtherCurrency { get; init; }
}
