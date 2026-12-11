using System.Globalization;
using System.Text.RegularExpressions;
using FinanceTracker.Contracts.Backups;

namespace FinanceTracker.Infrastructure.Backups;

/// <summary>
/// A daily or weekly backup time as the backup job's Quartz cron expression, in UTC, and back. A schedule set on the
/// Automation page that's neither reads as <see cref="BackupFrequency.Custom"/>.
/// </summary>
public static partial class BackupSchedule
{
    private static readonly string[] DayNames = ["SUN", "MON", "TUE", "WED", "THU", "FRI", "SAT"];

    /// <summary>
    /// The cron expression for a daily or weekly backup.
    /// </summary>
    /// <param name="frequency">Daily or weekly.</param>
    /// <param name="day">The day a weekly one runs on.</param>
    /// <param name="time">The time, in UTC.</param>
    /// <exception cref="ArgumentOutOfRangeException">The frequency is <see cref="BackupFrequency.Custom"/>.
    /// </exception>
    public static string ToExpression(BackupFrequency frequency, DayOfWeek day, TimeOnly time)
    {
        string minuteAndHour = string.Create(CultureInfo.InvariantCulture, $"0 {time.Minute} {time.Hour}");

        if (frequency == BackupFrequency.Daily)
        {
            return $"{minuteAndHour} * * ?";
        }

        if (frequency == BackupFrequency.Weekly)
        {
            return $"{minuteAndHour} ? * {DayNames[(int)day]}";
        }

        throw new ArgumentOutOfRangeException(nameof(frequency), frequency, "Only daily and weekly have a time.");
    }

    /// <summary>
    /// Reads a cron expression as a daily or weekly time, or as custom.
    /// </summary>
    /// <param name="expression">The backup job's cron expression.</param>
    /// <param name="day">The day a weekly one runs on, Sunday otherwise.</param>
    /// <param name="time">The time, in UTC, midnight for a custom one.</param>
    /// <returns>How often it runs.</returns>
    public static BackupFrequency Read(string expression, out DayOfWeek day, out TimeOnly time)
    {
        day = DayOfWeek.Sunday;
        time = TimeOnly.MinValue;

        Match daily = DailyExpression().Match(expression);
        if (daily.Success && TryTime(daily, out time))
        {
            return BackupFrequency.Daily;
        }

        Match weekly = WeeklyExpression().Match(expression);
        if (weekly.Success && TryTime(weekly, out time))
        {
            day = (DayOfWeek)Array.IndexOf(DayNames, weekly.Groups["day"].Value.ToUpperInvariant());
            return BackupFrequency.Weekly;
        }

        time = TimeOnly.MinValue;
        return BackupFrequency.Custom;
    }

    /// <summary>
    /// The time in a matched expression, when its hour and minute are a time of day.
    /// </summary>
    /// <param name="match">The matched expression.</param>
    /// <param name="time">The time.</param>
    private static bool TryTime(Match match, out TimeOnly time)
    {
        int hour = int.Parse(match.Groups["hour"].Value, CultureInfo.InvariantCulture);
        int minute = int.Parse(match.Groups["minute"].Value, CultureInfo.InvariantCulture);
        if (hour > 23 || minute > 59)
        {
            time = TimeOnly.MinValue;
            return false;
        }

        time = new TimeOnly(hour, minute);
        return true;
    }

    /// <summary>
    /// <c>0 m h * * ?</c>, every day at one time.
    /// </summary>
    [GeneratedRegex(@"^0 (?<minute>\d{1,2}) (?<hour>\d{1,2}) \* \* \?$")]
    private static partial Regex DailyExpression();

    /// <summary>
    /// <c>0 m h ? * DAY</c>, one day a week at one time.
    /// </summary>
    [GeneratedRegex(@"^0 (?<minute>\d{1,2}) (?<hour>\d{1,2}) \? \* (?<day>SUN|MON|TUE|WED|THU|FRI|SAT)$",
        RegexOptions.IgnoreCase)]
    private static partial Regex WeeklyExpression();
}
