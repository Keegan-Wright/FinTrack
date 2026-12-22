using System.Collections.Specialized;
using FinanceTracker.Infrastructure.Automation;
using FinanceTracker.Infrastructure.Common.Automation;
using FinanceTracker.Tests.Unit.Shared;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Quartz;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Automation;

/// <summary>
/// A job stored by a build with a module, e.g. AI, is removed with its schedule once the app runs without it. The
/// app's own jobs stay.
/// </summary>
public class UnloadableJobsTests : UnitTestBase
{
    private const string Kept = "KeptJob";
    private const string Gone = "ModuleJob";

    [Test]
    public async Task Remove_JobWhoseClassIsGone_DeletesItAndItsSchedule()
    {
        // Arrange
        string database = Path.Combine(Path.GetTempPath(), $"quartz-{Guid.NewGuid()}.db");
        string schedulerName = $"unloadable-{Guid.NewGuid()}";

        try
        {
            await using (ServiceProvider withModule = Start(database, schedulerName, withModule: true))
            {
                IScheduler first = await SchedulerAsync(withModule);
                await first.Shutdown(waitForJobsToComplete: true, CancellationToken);
            }

            await RenameJobClassAsync(database, Gone, "FinanceTracker.Gone.ModuleJob, FinanceTracker.Gone");

            await using ServiceProvider withoutModule = Start(database, schedulerName, withModule: false);
            IScheduler scheduler = await SchedulerAsync(withoutModule);

            // Act
            List<JobKey> removed =
                await UnloadableJobs.RemoveAsync(scheduler, NullLogger.Instance, CancellationToken);

            // Assert
            using (Assert.Multiple())
            {
                await Assert.That(removed).IsEquivalentTo([new JobKey(Gone)]);
                await Assert.That(await scheduler.GetJobDetail(new JobKey(Gone), CancellationToken)).IsNull();
                await Assert.That(await scheduler.GetTrigger(JobSchedules.KeyFor(Gone), CancellationToken)).IsNull();
                await Assert.That(await scheduler.GetJobDetail(new JobKey(Kept), CancellationToken)).IsNotNull();
            }

            await scheduler.Shutdown(waitForJobsToComplete: true, CancellationToken);
        }
        finally
        {
            File.Delete(database);
        }
    }

    /// <summary>
    /// Quartz on a SQLite file in place of Postgres, with the app's job and, as a build with the module, its job and
    /// schedule.
    /// </summary>
    private static ServiceProvider Start(string database, string scheduler, bool withModule)
    {
        ServiceCollection services = new();
        services.AddLogging();
        NameValueCollection properties = new() { ["quartz.scheduler.instanceName"] = scheduler };

        services.AddQuartz(properties, quartz =>
        {
            quartz.UsePersistentStore(store =>
            {
                store.UseSqlite($"Data Source={database}");
                store.ProvisionSchema();
            });
            quartz.AddJob<RecordingJob>(static job => job.WithIdentity(Kept).StoreDurably());
            if (withModule)
            {
                quartz.AddJob<CountingJob>(static job => job.WithIdentity(Gone).StoreDurably());
                quartz.AddTrigger(static trigger => JobSchedules.Configure(trigger, Gone, "A module's job",
                    "0 0 */4 * * ?", 0, []));
            }
        });

        return services.BuildServiceProvider();
    }

    private async Task<IScheduler> SchedulerAsync(ServiceProvider provider) =>
        await provider.GetRequiredService<ISchedulerFactory>().GetScheduler(CancellationToken);

    /// <summary>
    /// Points the stored job at a class no build has, as the module's job looks to a build without it.
    /// </summary>
    private async Task RenameJobClassAsync(string database, string job, string jobClass)
    {
        await using SqliteConnection connection = new($"Data Source={database}");
        await connection.OpenAsync(CancellationToken);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "UPDATE qrtz_job_details SET job_class_name = $class WHERE job_name = $job";
        command.Parameters.AddWithValue("$class", jobClass);
        command.Parameters.AddWithValue("$job", job);
        await command.ExecuteNonQueryAsync(CancellationToken);
    }
}
