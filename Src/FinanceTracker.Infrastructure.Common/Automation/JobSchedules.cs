using Quartz;

namespace FinanceTracker.Infrastructure.Common.Automation;

/// <summary>
/// The Quartz trigger that runs a job on its schedule, built the same way when it's first added and each time it's
/// changed. Cron is in UTC and a run that's still going when the next is due skips that one. Runs missed while the app
/// was down are caught up with one run as soon as it's back, then the schedule carries on from its next cron time, so
/// it stays on the hour it's set to. One run is enough, as a sync picks up everything since the last, and moving goals
/// on moves every event that's passed. Modules add their own jobs with these schedules too.
/// </summary>
public static class JobSchedules
{
    /// <summary>
    /// The trigger group a job's schedule is kept in, under the job's name.
    /// </summary>
    public const string ScheduleGroup = "schedules";

    /// <summary>
    /// The wait before a retry when none is set.
    /// </summary>
    public static readonly TimeSpan DefaultRetryWait = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Runs missed while the app was down run once when it's back, Quartz's FireOnceNow.
    /// </summary>
    public const CronTriggerMisfireInstruction MissedRuns = CronTriggerMisfireInstruction.FireAndProceed;

    /// <summary>
    /// The key of a job's schedule in Quartz.
    /// </summary>
    /// <param name="function">The job's name.</param>
    public static TriggerKey KeyFor(string function) => new(function, ScheduleGroup);

    /// <param name="function">The job's name.</param>
    /// <param name="description">What the job does.</param>
    /// <param name="expression">A Quartz cron expression, see <see cref="IsReadable"/>.</param>
    /// <param name="retries">How many times a failed run is retried.</param>
    /// <param name="retryIntervals">Seconds before each retry, the last used for any after it.</param>
    public static ITrigger Build(string function, string description, string expression, int retries,
        IReadOnlyList<int> retryIntervals)
    {
        TriggerBuilder<IJob> trigger = TriggerBuilder.Create();
        Configure(trigger, function, description, expression, retries, retryIntervals);

        return trigger.Build();
    }

    /// <summary>
    /// Sets up <paramref name="trigger"/> as the schedule, for a trigger Quartz builds itself, e.g. one declared in
    /// its configuration. See <see cref="Build"/>.
    /// </summary>
    /// <param name="trigger">The trigger.</param>
    /// <param name="function">The job's name.</param>
    /// <param name="description">What the job does.</param>
    /// <param name="expression">A Quartz cron expression.</param>
    /// <param name="retries">How many times a failed run is retried.</param>
    /// <param name="retryIntervals">Seconds before each retry, the last used for any after it.</param>
    public static void Configure(ITriggerConfigurator<IJob> trigger, string function, string description,
        string expression, int retries, IReadOnlyList<int> retryIntervals)
    {
        ArgumentNullException.ThrowIfNull(trigger);
        ArgumentNullException.ThrowIfNull(retryIntervals);

        trigger.WithIdentity(KeyFor(function))
            .ForJob(new JobKey(function))
            .WithDescription(description)
            .WithCronSchedule(expression, static cron => cron
                .InTimeZone(TimeZoneInfo.Utc)
                .WithMisfireInstruction(MissedRuns))
            .WithOverlapPolicy(OverlapPolicy.Skip)
            .WithRetryPolicy(RetryPolicyFor(retries, retryIntervals));
    }

    /// <summary>
    /// Whether Quartz can read <paramref name="expression"/>.
    /// </summary>
    /// <param name="expression">A Quartz cron expression.</param>
    public static bool IsReadable(string expression) => CronExpression.TryParse(expression, out _);

    /// <summary>
    /// The seconds before each retry, one per retry.
    /// </summary>
    /// <param name="policy">The schedule's retry policy, null for none.</param>
    public static int[] RetryIntervals(RetryPolicy? policy)
    {
        if (policy is null || policy.MaxAttempts == 0)
        {
            return [];
        }

        return Enumerable.Range(1, policy.MaxAttempts)
            .Select(attempt => (int)policy.DelayFor(attempt).TotalSeconds)
            .ToArray();
    }

    /// <summary>
    /// The retry policy for a schedule, none without retries.
    /// </summary>
    /// <param name="retries">How many times a failed run is retried.</param>
    /// <param name="retryIntervals">Seconds before each retry, the last used for any after it.</param>
    private static RetryPolicy RetryPolicyFor(int retries, IReadOnlyList<int> retryIntervals)
    {
        if (retries <= 0)
        {
            return RetryPolicy.None;
        }

        List<TimeSpan> delays = [];

        for (int retry = 0; retry < retries; retry++)
        {
            delays.Add(WaitBefore(retry, retryIntervals));
        }

        return RetryPolicy.Explicit(delays);
    }

    /// <summary>
    /// How long to wait before a retry, the default without intervals.
    /// </summary>
    /// <param name="retry">The retry, from 0.</param>
    /// <param name="retryIntervals">Seconds before each retry, the last used for any after it.</param>
    private static TimeSpan WaitBefore(int retry, IReadOnlyList<int> retryIntervals)
    {
        if (retryIntervals.Count == 0)
        {
            return DefaultRetryWait;
        }

        return TimeSpan.FromSeconds(retryIntervals[Math.Min(retry, retryIntervals.Count - 1)]);
    }
}
