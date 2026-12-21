using System.Globalization;
using System.Text;

namespace FinanceTracker.Tests.Integration.Performance;

/// <summary>
/// The session's measurements in Markdown, in the order the user went.
/// </summary>
public static class SessionReport
{
    /// <summary>
    /// The report.
    /// </summary>
    /// <param name="steps">Each step's measurements.</param>
    /// <param name="seeding">How long making up the history took.</param>
    /// <param name="slowdown">How many times slower the browser's CPU ran.</param>
    /// <param name="image">The image the app ran on, null for the tests' app.</param>
    public static string Write(IReadOnlyList<SessionStepResult> steps, TimeSpan seeding, int slowdown, string? image)
    {
        StringBuilder report = new();
        report.AppendLine("# Session").AppendLine();

        string app = image is null
            ? "The app the tests build, so no server CPU or memory, set FINTRACK_PERF_IMAGE for those."
            : $"The app on the image {image}.";

        report.AppendLine(CultureInfo.InvariantCulture,
            $"{PerformanceSettings.SessionTransactions:N0} made up transactions over " +
            $"{PerformanceSettings.SessionYears} years on {PerformanceSettings.SessionAccounts} accounts, made up in " +
            $"{seeding.TotalMinutes:N1} minutes. The session timed {PerformanceSettings.SessionRuns} times after a " +
            $"warm up, in Chromium with its CPU {slowdown} times slower. {app}");

        report.AppendLine();

        report.AppendLine("Each step until nothing on the page is loading. Server CPU is the app's CPU time for the " +
                          "step, memory the app's after it. Database is what the app ran in Postgres for the step.");

        report.AppendLine();
        report.AppendLine("| Step | Median | Slowest | Server CPU | Server memory | Statements | Database time |");
        report.AppendLine("|---|---|---|---|---|---|---|");

        foreach (SessionStepResult step in steps)
        {
            IReadOnlyList<SessionMeasurement> runs = step.Runs;

            report.AppendLine(CultureInfo.InvariantCulture,
                $"| {step.Name} | {Milliseconds(Median(runs.Select(static x => x.Time)))} | " +
                $"{Milliseconds(runs.Max(static x => x.Time))} | {ServerCpu(runs)} | {ServerMemory(runs)} | " +
                $"{Median(runs.Select(static x => x.Database.Calls)):N0} | " +
                $"{Milliseconds(Median(runs.Select(static x => x.Database.Time)))} |");
        }

        long? peak = steps.SelectMany(static x => x.Runs).Max(static x => x.ServerMemoryBytes);

        if (peak is { } peakBytes)
        {
            report.AppendLine();
            report.AppendLine(CultureInfo.InvariantCulture, $"The app's memory peaked at {Megabytes(peakBytes)}.");
        }

        report.AppendLine();
        report.AppendLine("Where each step's time went in the browser, from one more run with its CPU profiled.");
        report.AppendLine();
        report.AppendLine("| Step | Most time |");
        report.AppendLine("|---|---|");

        foreach (SessionStepResult step in steps)
        {
            IEnumerable<string> scripts = step.Profile.ByScript.Take(4)
                .Select(static x => $"{x.Key} {Milliseconds(x.Value)}");

            report.AppendLine(CultureInfo.InvariantCulture, $"| {step.Name} | {string.Join(", ", scripts)} |");
        }

        return report.ToString();
    }

    private static string ServerCpu(IReadOnlyList<SessionMeasurement> runs)
    {
        if (runs.Any(static x => x.ServerCpu is null))
        {
            return "-";
        }

        return Milliseconds(Median(runs.Select(static x => x.ServerCpu!.Value)));
    }

    private static string ServerMemory(IReadOnlyList<SessionMeasurement> runs)
    {
        long? most = runs.Max(static x => x.ServerMemoryBytes);

        return most is { } bytes ? Megabytes(bytes) : "-";
    }

    private static T Median<T>(IEnumerable<T> values)
    {
        List<T> ordered = values.Order().ToList();

        return ordered[ordered.Count / 2];
    }

    private static string Milliseconds(TimeSpan time) =>
        string.Create(CultureInfo.InvariantCulture, $"{time.TotalMilliseconds:N0} ms");

    private static string Megabytes(long bytes) =>
        string.Create(CultureInfo.InvariantCulture, $"{bytes / 1024.0 / 1024.0:N0} MB");
}
