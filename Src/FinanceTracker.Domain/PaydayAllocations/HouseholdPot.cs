namespace FinanceTracker.Domain.PaydayAllocations;

/// <summary>
/// The household's pay shared out for a payday, see <see cref="HouseholdPotCalculator"/>.
/// </summary>
/// <param name="Shares">What each person pays in.</param>
/// <param name="Result">The lines filled from it.</param>
/// <param name="Transfers">The transfers to make, people paying in first.</param>
public sealed record HouseholdPot(
    IReadOnlyList<PotShare> Shares,
    AllocationResult Result,
    IReadOnlyList<AllocationTransfer> Transfers)
{
    /// <summary>
    /// Whether anyone's pay is still expected.
    /// </summary>
    public bool IsExpected => Shares.Any(static x => x.Earner.IsExpected);
}
