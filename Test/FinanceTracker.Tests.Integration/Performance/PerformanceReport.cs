using System.Globalization;
using System.Text;

namespace FinanceTracker.Tests.Integration.Performance;

/// <summary>
/// The measurements in Markdown, slowest first within each group.
/// </summary>
public static class PerformanceReport
{
    public static string Write(IReadOnlyList<PerformanceResult> results, IReadOnlyList<PageTiming> pages,
        IReadOnlyList<PageProfile> profiles, int transactions, int runs, int slowdown, string? image)
    {
        StringBuilder report = new();
        report.AppendLine("# Performance").AppendLine();

        string browserApp = image is null
            ? "Pages on the app the tests build."
            : $"Pages on the image {image}.";

        report.AppendLine(CultureInfo.InvariantCulture,
            $"{transactions:N0} made up transactions over three years. Each timed {runs} times after a warm up. " +
            $"Pages in Chromium with its CPU {slowdown} times slower, each a full load with the app cached. " +
            $"{browserApp}");

        report.AppendLine();
        report.AppendLine("| Page | What | Median | Slowest | Size |");
        report.AppendLine("|---|---|---|---|---|");

        foreach (IGrouping<string, PerformanceResult> group in results.GroupBy(static x => x.Group))
        {
            foreach (PerformanceResult result in group.OrderByDescending(static x => x.Median))
            {
                report.AppendLine(CultureInfo.InvariantCulture,
                    $"| {result.Group} | {result.Name} | {Milliseconds(result.Median)} | " +
                    $"{Milliseconds(result.Slowest)} | {Size(result.Bytes)} |");
            }
        }

        report.AppendLine();

        report.AppendLine("Pages, each from when the browser asked for it. Shown is the server's page painted, " +
                          "interactive is the app running in the browser, loaded is nothing left loading.");

        report.AppendLine();
        report.AppendLine("| Page | Shown | Interactive | Loaded | Slowest loaded |");
        report.AppendLine("|---|---|---|---|---|");

        foreach (PageTiming page in pages.OrderByDescending(static x => x.Loaded))
        {
            report.AppendLine(CultureInfo.InvariantCulture,
                $"| {page.Name} | {Milliseconds(page.Shown)} | {Milliseconds(page.Interactive)} | " +
                $"{Milliseconds(page.Loaded)} | {Milliseconds(page.SlowestLoaded)} |");
        }

        foreach (PageProfile profile in profiles)
        {
            report.AppendLine();
            report.AppendLine(CultureInfo.InvariantCulture, $"Where {profile.Name}'s time went in the browser.");
            report.AppendLine();
            report.AppendLine("| Script | Time |");
            report.AppendLine("|---|---|");

            foreach (KeyValuePair<string, TimeSpan> script in profile.ByScript.Take(12))
            {
                report.AppendLine(CultureInfo.InvariantCulture, $"| {script.Key} | {Milliseconds(script.Value)} |");
            }
        }

        return report.ToString();
    }

    private static string Milliseconds(TimeSpan time) =>
        string.Create(CultureInfo.InvariantCulture, $"{time.TotalMilliseconds:N0} ms");

    private static string Size(long? bytes)
    {
        if (bytes is not { } size)
        {
            return string.Empty;
        }

        return size < 1024 * 1024
            ? string.Create(CultureInfo.InvariantCulture, $"{size / 1024.0:N0} KB")
            : string.Create(CultureInfo.InvariantCulture, $"{size / 1024.0 / 1024.0:N1} MB");
    }
}
