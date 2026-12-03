namespace FinanceTracker.Domain.PaydayAllocations;

/// <summary>
/// One line of an allocation worked out for a payday, see <see cref="PaydayAllocationCalculator"/>.
/// </summary>
/// <param name="Line">The line.</param>
/// <param name="Name">What it's for, its budget's, goal's or debt's name, its own name, or null for bills and the
/// remainder, which the page names.</param>
/// <param name="Asked">What it asks for.</param>
/// <param name="Given">What it gets, less than asked when the money runs out.</param>
/// <param name="IsMissing">Whether its budget, goal or debt is gone, deleted or no longer shared, so it asks
/// nothing.</param>
public sealed record AllocatedLine(AllocationLine Line, string? Name, decimal Asked, decimal Given, bool IsMissing)
{
    /// <summary>
    /// How much short of what it asks it is.
    /// </summary>
    public decimal ShortBy => Asked - Given;
}
