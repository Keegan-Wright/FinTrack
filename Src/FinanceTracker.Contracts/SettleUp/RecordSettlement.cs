namespace FinanceTracker.Contracts.SettleUp;

/// <summary>
/// The user saying money settled up some of what's owed with a household member.
/// </summary>
public class RecordSettlement
{
    /// <summary>
    /// The longest a note can be.
    /// </summary>
    public const int MaxNoteLength = 200;

    /// <summary>
    /// Which way the money went.
    /// </summary>
    public SettlementDirection Direction { get; set; }

    /// <summary>
    /// How much, more than 0.
    /// </summary>
    public decimal? Amount { get; set; }

    /// <summary>
    /// The day it was paid, null for today.
    /// </summary>
    public DateOnly? On { get; set; }

    /// <summary>
    /// The payment that settled it, one offered, null when it was cash or another way.
    /// </summary>
    public Guid? TransactionId { get; set; }

    /// <summary>
    /// What it was, null for nothing.
    /// </summary>
    public string? Note { get; set; }
}
