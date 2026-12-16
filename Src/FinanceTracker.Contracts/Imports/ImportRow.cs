using System.ComponentModel;

namespace FinanceTracker.Contracts.Imports;

/// <summary>
/// A transaction read from an import file.
/// </summary>
public class ImportRow
{
    /// <summary>
    /// Where it is in the file, the row for a CSV and the transaction's number for OFX and QIF, counted from 1.
    /// </summary>
    [Description("Where it is in the file, counted from 1")]
    public int Line { get; init; }

    /// <summary>
    /// The day it happened.
    /// </summary>
    [Description("The day it happened")]
    public DateOnly Date { get; init; }

    /// <summary>
    /// What it was, usually who it was with.
    /// </summary>
    [Description("What it was, usually who it was with")]
    public required string Description { get; init; }

    /// <summary>
    /// How much it was, negative for money going out.
    /// </summary>
    [Description("How much it was, negative for money going out")]
    public decimal Amount { get; init; }

    /// <summary>
    /// The bank's reference for it, if the file has one.
    /// </summary>
    [Description("The bank's reference for it")]
    public string? Reference { get; init; }

    /// <summary>
    /// The transaction already in FinTrack it looks to be, null when it looks new.
    /// </summary>
    [Description("The transaction already in FinTrack it looks to be, null when it looks new")]
    public ImportMatch? Match { get; set; }
}
