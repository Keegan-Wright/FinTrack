using Quartz;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Automation;

/// <summary>
/// A job that runs until <see cref="Release"/>, so a test can catch it running.
/// </summary>
public sealed class HeldJob : IJob
{
    private static TaskCompletionSource StartedSource = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private static TaskCompletionSource ReleaseSource = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public static Task Started => StartedSource.Task;

    public static void Reset()
    {
        StartedSource = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        ReleaseSource = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    public static void Release() => ReleaseSource.TrySetResult();

    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken)
    {
        StartedSource.TrySetResult();
        await ReleaseSource.Task.WaitAsync(cancellationToken);
    }
}
