using System.ComponentModel;

namespace FinanceTracker.Contracts.Imports;

/// <summary>
/// A file the user imported, which can be undone.
/// </summary>
public class PastImport
{
    /// <summary>
    /// Its id.
    /// </summary>
    [Description("The import's id")]
    public Guid Id { get; init; }

    /// <summary>
    /// The account or card it went into.
    /// </summary>
    [Description("The account it went into")]
    public Guid AccountId { get; init; }

    /// <summary>
    /// The account's name.
    /// </summary>
    [Description("The account's name")]
    public required string AccountName { get; init; }

    /// <summary>
    /// What the file was called.
    /// </summary>
    [Description("What the file was called")]
    public required string FileName { get; init; }

    /// <summary>
    /// When it was imported, in UTC.
    /// </summary>
    [Description("When it was imported, in UTC")]
    public DateTime ImportedAt { get; init; }

    /// <summary>
    /// The first day of its transactions.
    /// </summary>
    [Description("The first day of its transactions")]
    public DateOnly From { get; init; }

    /// <summary>
    /// The last day of its transactions.
    /// </summary>
    [Description("The last day of its transactions")]
    public DateOnly To { get; init; }

    /// <summary>
    /// How many transactions it brought in.
    /// </summary>
    [Description("How many transactions it brought in")]
    public int TransactionCount { get; init; }

    /// <summary>
    /// How many of them the user has since added to, a note, tags, a split or a document, which go too if it's
    /// undone.
    /// </summary>
    [Description("How many of them the user has added a note, tags, a split or a document to")]
    public int ChangedCount { get; init; }
}
