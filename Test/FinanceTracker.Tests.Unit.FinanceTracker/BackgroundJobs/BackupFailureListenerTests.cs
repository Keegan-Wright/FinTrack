using System.Collections.Specialized;
using FinanceTracker;
using FinanceTracker.BackgroundJobs;
using FinanceTracker.Infrastructure.Automation;
using FinanceTracker.Infrastructure.Backups;
using FinanceTracker.Tests.Unit.Shared;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Quartz;

namespace FinanceTracker.Tests.Unit.FinanceTracker.BackgroundJobs;

/// <summary>
/// Against a real in-memory Quartz, as the listener relies on Quartz deciding on a retry before telling it.
/// </summary>
public class BackupFailureListenerTests
{
    private readonly IBackupHealthService _backupHealthService = Substitute.For<IBackupHealthService>();
    private readonly ISyncNotifier _syncNotifier = Substitute.For<ISyncNotifier>();
    private readonly Attempts _attempts = new();

    [Test]
    public async Task AFailedBackup_IsRecordedOnceItsRetriesRunOut()
    {
        // Arrange, one retry
        TaskCompletionSource<int> recorded = WhenRecorded();
        await using ServiceProvider provider = Build(RetryPolicy.Explicit([TimeSpan.FromMilliseconds(100)]));
        IScheduler scheduler = await provider.GetRequiredService<ISchedulerFactory>().GetScheduler();

        // Act
        await scheduler.Start();

        // Assert, recorded after the retry, not the first attempt
        int attemptsWhenRecorded = await recorded.Task.WaitAsync(TestTimeouts.Wait);
        await scheduler.Shutdown(waitForJobsToComplete: true);
        using (Assert.Multiple())
        {
            await Assert.That(attemptsWhenRecorded).IsEqualTo(2);
            await _backupHealthService.Received(1).RecordFailureAsync("The backup failed. The disk is full",
                Arg.Any<CancellationToken>());
            await _syncNotifier.Received(1).JobChangedAsync(JobNames.Backup);
        }
    }

    [Test]
    public async Task AFailedBackupWithoutRetries_IsRecorded()
    {
        // Arrange, retries turned off on the Automation page
        TaskCompletionSource<int> recorded = WhenRecorded();
        await using ServiceProvider provider = Build(RetryPolicy.None);
        IScheduler scheduler = await provider.GetRequiredService<ISchedulerFactory>().GetScheduler();

        // Act
        await scheduler.Start();

        // Assert
        int attemptsWhenRecorded = await recorded.Task.WaitAsync(TestTimeouts.Wait);
        await scheduler.Shutdown(waitForJobsToComplete: true);
        await Assert.That(attemptsWhenRecorded).IsEqualTo(1);
    }

    private TaskCompletionSource<int> WhenRecorded()
    {
        TaskCompletionSource<int> recorded = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _backupHealthService.RecordFailureAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(_ =>
        {
            recorded.TrySetResult(_attempts.Count);
            return Task.CompletedTask;
        });
        return recorded;
    }

    /// <summary>
    /// A failing job named as the backup job, its listener registered as the app does, fired once now.
    /// </summary>
    private ServiceProvider Build(RetryPolicy retryPolicy)
    {
        ServiceCollection services = new();
        services.AddLogging();
        services.AddSingleton(_backupHealthService);
        services.AddSingleton(_syncNotifier);
        services.AddSingleton(_attempts);
        NameValueCollection properties = new() { ["quartz.scheduler.instanceName"] = $"backup-{Guid.NewGuid()}" };
        services.AddQuartz(properties, quartz =>
        {
            quartz.AddJob<CountedFailingJob>(static job => job.WithIdentity(JobNames.Backup).StoreDurably());
            quartz.AddJobListener<BackupFailureListener>([NameMatcher<JobKey>.NameEquals(JobNames.Backup)]);
            quartz.AddTrigger(trigger => trigger
                .ForJob(JobNames.Backup)
                .StartNow()
                .WithRetryPolicy(retryPolicy));
        });
        return services.BuildServiceProvider();
    }
}
