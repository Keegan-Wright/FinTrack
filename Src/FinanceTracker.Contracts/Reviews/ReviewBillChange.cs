namespace FinanceTracker.Contracts.Reviews;

/// <summary>
/// A bill that started, changed price or ended in a review's period.
/// </summary>
public class ReviewBillChange
{
    /// <summary>
    /// The bill.
    /// </summary>
    public Guid BillId { get; init; }

    /// <summary>
    /// The bill's name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// How it changed.
    /// </summary>
    public ReviewBillChangeKind Kind { get; init; }

    /// <summary>
    /// The day it changed.
    /// </summary>
    public DateOnly On { get; init; }

    /// <summary>
    /// What it cost before a price change, null for the other kinds.
    /// </summary>
    public decimal? From { get; init; }

    /// <summary>
    /// What it costs, after a price change.
    /// </summary>
    public decimal Amount { get; init; }
}
