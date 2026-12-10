using FinanceTracker.Ai.Receipts;
using FinanceTracker.Infrastructure.Common.Automation;

namespace FinanceTracker.Ai;

/// <summary>
/// The AI module's jobs that run on a schedule, with the schedule each is given the first time the app starts, declared
/// to Quartz in <c>AddFinTrackAi</c>. Like the app's own, changes made on the automation page are kept from then on.
/// </summary>
public static class AiScheduledJobs
{
    /// <summary>
    /// Every scheduled job. Receipts are read every 15 minutes, often enough that new ones don't wait long, and few
    /// enough runs that its history doesn't push the other jobs' out.
    /// </summary>
    public static IReadOnlyList<ScheduledJob> All { get; } =
    [
        new(nameof(ReadReceiptsAsync), "Reads the text of new receipts for users with AI turned on",
            "0 */15 * * * ?", 1, [10, 20, 30])
    ];
}
