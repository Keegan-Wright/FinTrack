using FinanceTracker.AppHost.ServiceDefaults;
using FinanceTracker.BackgroundJobs;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Infrastructure.Automation;
using FinanceTracker.Infrastructure.Backups;
using FinanceTracker.Infrastructure.Common.Automation;
using FinanceTracker.Infrastructure.Common.Encryption;
using Quartz;

namespace FinanceTracker.Extensions;

/// <summary>
/// Sets up scheduled backups, off unless their folder is configured.
/// </summary>
public static class BackupExtensions
{
    extension(WebApplicationBuilder builder)
    {
        /// <summary>
        /// Where scheduled backups go, and when that's set, the backup key ring, what uses it and the backup job.
        /// Startup stops with a clear message when the folder is set without the key ring. The services are registered
        /// by hand rather than by attribute, as most need the key ring, which is only there when backups are on.
        /// </summary>
        public WebApplicationBuilder AddFinTrackBackups()
        {
            BackupStorageSettings storageSettings =
                BackupStorageSettings.From(builder.Configuration.GetValue<string>(FinTrackEnvironment.BackupPath));

            builder.Services.AddSingleton(storageSettings);

            if (!storageSettings.IsEnabled)
            {
                builder.Services.AddScoped<IBackupService, DisabledBackupService>();

                return builder;
            }

            string keys = builder.Configuration.GetValue<string>(FinTrackEnvironment.BackupEncryptionKeys)
                          ?? throw new InvalidOperationException(
                              $"{FinTrackEnvironment.BackupPath} is set, " +
                              $"so {FinTrackEnvironment.BackupEncryptionKeys} is needed too. " +
                              "It's the backup key ring, made like the encryption keys.");

            BackupKeyring keyring = new(EncryptionConfiguration.Parse(keys,
                builder.Configuration.GetValue<int>(FinTrackEnvironment.BackupEncryptionCurrentKeyId)));

            builder.Services.AddSingleton(keyring);
            builder.Services.AddSingleton<IBackupPasswordProtector, BackupPasswordProtector>();
            builder.Services.AddSingleton<IBackupSettingsService, BackupSettingsService>();
            builder.Services.AddSingleton<IEncryptionKeyRotator, BackupPasswordKeyRotator>();
            builder.Services.AddSingleton<IBackupFolder, BackupFolder>();
            builder.Services.AddSingleton<IPostgresClient>(static _ => new PostgresClient());
            builder.Services.AddSingleton<IBackupRunner, BackupRunner>();
            builder.Services.AddSingleton<IBackupAdminNotices, BackupAdminNotices>();
            builder.Services.AddSingleton<IBackupHealthService, BackupHealthService>();
            builder.Services.AddSingleton<IBackupChecker, BackupChecker>();
            builder.Services.AddScoped<IBackupService, BackupService>();

            // Quartz merges this with the app's own AddQuartz, declared the same way as the other jobs
            builder.Services.AddQuartz(static quartz =>
            {
                quartz.AddJob<RunScheduledBackupAsync>(static job =>
                    job.WithIdentity(JobNames.Backup)
                        .StoreDurably());
                quartz.AddJob<CheckScheduledBackupAsync>(static job =>
                    job.WithIdentity(JobNames.BackupCheck)
                        .StoreDurably());
                quartz.AddJobListener<BackupFailureListener>(
                    [NameMatcher<JobKey>.NameEquals(JobNames.Backup)]);

                foreach (ScheduledJob job in BackupScheduledJobs.All)
                {
                    quartz.AddTrigger(trigger => JobSchedules.Configure(trigger, job.Function, job.Description,
                        job.Expression, job.Retries, job.RetryIntervals));
                }
            });

            return builder;
        }
    }

    extension(WebApplication app)
    {
        /// <summary>
        /// Gives the backup gauges the newest backup and whether backups need attention, so they read right from the
        /// first export rather than after the next backup. Nothing when backups are off. Run once the database is
        /// migrated.
        /// </summary>
        public async Task ReportBackupMetricsAsync()
        {
            if (!app.Services.GetRequiredService<BackupStorageSettings>().IsEnabled)
            {
                return;
            }

            await app.Services.GetRequiredService<IBackupHealthService>().ReportMetricsAsync(CancellationToken.None);
        }

        /// <summary>
        /// Removes the backup jobs and their schedules from Quartz's store when backups are off, e.g. after their
        /// folder was unset, so the scheduler never fires a job whose services aren't registered. Run before the app
        /// starts.
        /// </summary>
        public async Task RemoveBackupJobsWhenOffAsync()
        {
            if (app.Services.GetRequiredService<BackupStorageSettings>().IsEnabled)
            {
                return;
            }

            IScheduler scheduler = await app.Services.GetRequiredService<ISchedulerFactory>().GetScheduler();

            foreach (ScheduledJob job in BackupScheduledJobs.All)
            {
                await scheduler.DeleteJob(new JobKey(job.Function));
            }
        }
    }
}
