using Quartz;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Automation;

/// <summary>
/// A job that does nothing but count its runs, for the automation service's scheduler.
/// </summary>
public sealed class RecordingJob : IJob
{
    private static int RunCount;

    public static int Runs => RunCount;

    public ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref RunCount);

        return ValueTask.CompletedTask;
    }
}
