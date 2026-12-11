using Quartz;

namespace FinanceTracker.Tests.Unit.FinanceTracker.BackgroundJobs;

/// <summary>
/// A job that always fails and counts its attempts, to see what's told once retries run out.
/// </summary>
/// <param name="attempts">Counts each attempt.</param>
public sealed class CountedFailingJob(Attempts attempts) : IJob
{
    public ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken)
    {
        attempts.Add();
        throw new InvalidOperationException("The disk is full");
    }
}
