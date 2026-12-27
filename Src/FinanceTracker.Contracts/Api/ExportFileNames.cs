using FinanceTracker.Contracts.OtherApps;
using FinanceTracker.Contracts.Reports;

namespace FinanceTracker.Contracts.Api;

/// <summary>
/// What an export's file is called, the same whether the server names the download or the browser saves it.
/// </summary>
public static class ExportFileNames
{
    /// <summary>
    /// The PDF's name inside the "if something happens to me" pack's zip.
    /// </summary>
    public const string EmergencyPackPdf = "if-something-happens-to-me.pdf";

    /// <summary>
    /// e.g. <c>fintrack-transactions-2026-11-04.csv</c>.
    /// </summary>
    public static string Transactions(DateTimeOffset now) => $"fintrack-transactions-{now:yyyy-MM-dd}.csv";

    /// <summary>
    /// e.g. <c>fintrack-backup-2026-11-04.zip</c>.
    /// </summary>
    public static string Backup(DateTimeOffset now) => $"fintrack-backup-{now:yyyy-MM-dd}.zip";

    /// <summary>
    /// e.g. <c>fintrack-for-actual-2026-12-26.zip</c>, what moves to another app.
    /// </summary>
    /// <param name="app">The app.</param>
    /// <param name="now">When it's made.</param>
    public static string App(OtherApp app, DateTimeOffset now) =>
        $"fintrack-for-{app.ToString().ToLowerInvariant()}-{now:yyyy-MM-dd}.zip";

    /// <summary>
    /// e.g. <c>fintrack-statement-2026-11.pdf</c> for the period named after November 2026.
    /// </summary>
    public static string Statement(int year, int month) => $"fintrack-statement-{year:D4}-{month:D2}.pdf";

    /// <summary>
    /// e.g. <c>fintrack-review-2026-10.pdf</c>, a monthly review.
    /// </summary>
    /// <param name="year">The year.</param>
    /// <param name="month">The month the review is named after.</param>
    public static string Review(int year, int month) => $"fintrack-review-{year:D4}-{month:D2}.pdf";

    /// <summary>
    /// e.g. <c>fintrack-review-2026.pdf</c> for a calendar year, or <c>fintrack-review-2026-2027-tax-year.pdf</c>
    /// for the tax year starting in 2026.
    /// </summary>
    /// <param name="year">The year, the year it starts in for a tax year.</param>
    /// <param name="taxYear">Whether it's the tax year.</param>
    public static string YearReview(int year, bool taxYear)
    {
        if (taxYear)
        {
            return $"fintrack-review-{year:D4}-{year + 1:D4}-tax-year.pdf";
        }

        return $"fintrack-review-{year:D4}.pdf";
    }

    /// <summary>
    /// e.g. <c>fintrack-net-worth-2026-11-04.pdf</c>.
    /// </summary>
    /// <param name="now">When it's made.</param>
    public static string NetWorth(DateTimeOffset now) => $"fintrack-net-worth-{now:yyyy-MM-dd}.pdf";

    /// <summary>
    /// e.g. <c>fintrack-looking-ahead-2026-11-04.pdf</c>, the net worth projection.
    /// </summary>
    /// <param name="now">When it's made.</param>
    public static string Projection(DateTimeOffset now) => $"fintrack-looking-ahead-{now:yyyy-MM-dd}.pdf";

    /// <summary>
    /// e.g. <c>fintrack-pack-2026-12-21.zip</c>, the "if something happens to me" pack made on that day.
    /// </summary>
    /// <param name="now">When it was made, where the user is.</param>
    public static string EmergencyPack(DateTimeOffset now) => $"fintrack-pack-{now:yyyy-MM-dd}.zip";

    /// <summary>
    /// e.g. <c>fintrack-report-by-tag-2026-11-04.pdf</c>.
    /// </summary>
    public static string Report(ReportBreakdown breakdown, DateTimeOffset now)
    {
        string kind = breakdown switch
        {
            ReportBreakdown.ByAccount => "by-account",
            ReportBreakdown.ByTag => "by-tag",
            ReportBreakdown.Trends => "trends",
            ReportBreakdown.Compare => "compare",
            ReportBreakdown.NeedsAndWants => "needs-and-wants",
            ReportBreakdown.Places => "places",
            ReportBreakdown.Calendar => "calendar",
            ReportBreakdown.Inflation => "inflation",
            _ => "over-time"
        };

        return $"fintrack-report-{kind}-{now:yyyy-MM-dd}.pdf";
    }
}
