using Microsoft.Extensions.Logging;
using Quartz;

namespace FinanceTracker.Infrastructure.Automation;

/// <summary>
/// Removes jobs Quartz has stored whose class this build doesn't have, e.g. a module's job after moving to an image
/// without the module. Left in, each run of one fails and leaves its schedule in error.
/// </summary>
public static class UnloadableJobs
{
    /// <summary>
    /// Deletes every stored job whose class can't be loaded, with its schedules. Run before the scheduler starts.
    /// </summary>
    /// <param name="scheduler">Quartz's scheduler.</param>
    /// <param name="logger">Logs each job removed.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>The jobs removed.</returns>
    public static async Task<List<JobKey>> RemoveAsync(IScheduler scheduler, ILogger logger,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(scheduler);

        List<JobKey> removed = [];

        foreach (JobKey job in await scheduler.GetJobKeys(GroupMatcher<JobKey>.AnyGroup(), cancellationToken))
        {
            IJobDetail? detail = await scheduler.GetJobDetail(job, cancellationToken);

            if (detail is null || CanLoad(detail.JobType))
            {
                continue;
            }

            await scheduler.DeleteJob(job, cancellationToken);
            logger.LogUnloadableJobRemoved(job.Name, detail.JobType.FullName);
            removed.Add(job);
        }

        return removed;
    }

    /// <summary>
    /// Whether this build has the job's class. Quartz keeps it by name and only loads it when asked, throwing when it
    /// can't.
    /// </summary>
    /// <param name="jobType">The stored job's class.</param>
    private static bool CanLoad(JobType jobType)
    {
        try
        {
            _ = jobType.Type;

            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }
}
