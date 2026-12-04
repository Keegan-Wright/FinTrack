namespace FinanceTracker.Infrastructure.PaydayAllocations;

/// <summary>
/// What working out a payday does with its record, see <see cref="PaydayAllocationWorkings"/>.
/// </summary>
internal enum PaydayRecordUse
{
    /// <summary>
    /// None, for a suggestion, which has no paydays of its own.
    /// </summary>
    None = 1,

    /// <summary>
    /// Read and brought up to date in memory, nothing saved.
    /// </summary>
    Read = 2,

    /// <summary>
    /// Tracked, a new one added to the context, saved by the caller.
    /// </summary>
    Track = 3
}
