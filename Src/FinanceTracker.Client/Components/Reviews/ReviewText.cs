using FinanceTracker.Client.Components.PaydayAllocations;
using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Contracts.Reviews;

namespace FinanceTracker.Client.Components.Reviews;

/// <summary>
/// What the monthly review page says of the payday allocation, the rest is <see cref="ReviewWording"/>.
/// </summary>
public static class ReviewText
{
    /// <summary>
    /// What a payday allocation line is called in the review.
    /// </summary>
    /// <param name="line">The line.</param>
    public static string PaydayLine(ReviewPaydayLine line) =>
        line.Name ?? PaydayAllocationText.UnnamedLine(line.Kind);

    /// <summary>
    /// e.g. <c>Seen moving</c> or <c>Not done</c>, whether a payday line was followed.
    /// </summary>
    /// <param name="progress">How far it got.</param>
    public static string Followed(AllocationLineProgress progress) => progress switch
    {
        AllocationLineProgress.Seen => "Seen moving",
        AllocationLineProgress.ByHand => "Ticked off",
        AllocationLineProgress.NothingToMove => "Nothing to move",
        _ => "Not done"
    };

    /// <summary>
    /// e.g. <c>3 of 5 lines followed</c>.
    /// </summary>
    /// <param name="lines">The payday's lines.</param>
    public static string FollowedCount(IReadOnlyCollection<ReviewPaydayLine> lines)
    {
        int followed = lines.Count(static x => x.Progress != AllocationLineProgress.Waiting);

        return $"{followed} of {lines.Count} lines followed";
    }

}
