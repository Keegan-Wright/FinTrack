namespace FinanceTracker.Domain.PaydayAllocations;

/// <summary>
/// An allocation worked out for a payday, see <see cref="PaydayAllocationCalculator"/>.
/// </summary>
/// <param name="Amount">What was shared out.</param>
/// <param name="Lines">Each line, in order.</param>
public sealed record AllocationResult(decimal Amount, IReadOnlyList<AllocatedLine> Lines)
{
    /// <summary>
    /// What no line took, left to assign. 0 when a remainder line takes it, or when the money ran out.
    /// </summary>
    public decimal Left => Amount - Lines.Sum(static x => x.Given);

    /// <summary>
    /// How much more the lines ask than there was, 0 when every line got what it asked.
    /// </summary>
    public decimal ShortBy => Lines.Sum(static x => x.ShortBy);
}
