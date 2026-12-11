using FinanceTracker.Ai;
using FinanceTracker.Infrastructure.Common.Automation;

namespace FinanceTracker.Tests.Unit.Ai;

/// <summary>
/// The module's jobs start on schedules Quartz can read, as the app's do.
/// </summary>
[Category("AiModule")]
public class AiScheduledJobsTests
{
    [Test]
    public async Task ScheduledJobs_StartOnSchedulesQuartzCanRead()
    {
        using (Assert.Multiple())
        {
            foreach (ScheduledJob job in AiScheduledJobs.All)
            {
                await Assert.That(JobSchedules.IsReadable(job.Expression)).IsTrue().Because(job.Function);
            }
        }
    }
}
