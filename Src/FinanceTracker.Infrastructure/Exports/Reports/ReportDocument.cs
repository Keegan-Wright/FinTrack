using FinanceTracker.Contracts.Reports;
using FinanceTracker.Infrastructure.Exports.Pdf;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;
using static FinanceTracker.Infrastructure.Exports.Pdf.PdfFormat;
using static FinanceTracker.Infrastructure.Exports.Pdf.PdfTheme;

namespace FinanceTracker.Infrastructure.Exports.Reports;

/// <summary>
/// Lays a <see cref="ReportContent"/> out as the reports page shows it. Over time, the totals, then each year's
/// months as a chart and a table. By account or tag, a table of each, then each one's years the same way. The other
/// reports each have their own section, e.g. <see cref="TrendsReportSection"/>.
/// </summary>
public sealed class ReportDocument : FinTrackDocument
{
    /// <summary>
    /// Room for a heading and a chart, so a heading at the foot of a page moves over with its chart.
    /// </summary>
    private const float HeadingAndChart = 190;

    private readonly ReportContent _report;

    /// <param name="report">The report to print.</param>
    public ReportDocument(ReportContent report)
        : base(report.MadeOn)
    {
        _report = report;
    }

    /// <inheritdoc/>
    protected override string Title => _report.Breakdown switch
    {
        ReportBreakdown.ByAccount => "Report by account",
        ReportBreakdown.ByTag => "Report by tag",
        ReportBreakdown.Trends => "Spending trends",
        ReportBreakdown.Compare => "Months compared",
        ReportBreakdown.NeedsAndWants => "Needs and wants",
        ReportBreakdown.Places => "Places",
        ReportBreakdown.Calendar => "Spending by day",
        ReportBreakdown.Inflation => "What you pay against a year earlier",
        _ => "Report over time"
    };

    /// <inheritdoc/>
    protected override string Covers
    {
        get
        {
            if (_report.From is { } from && _report.To is { } to)
            {
                return DateRange(from, to);
            }

            if (_report.From is { } start)
            {
                return $"From {LongDate(start)}";
            }

            if (_report.To is { } end)
            {
                return $"Up to {LongDate(end)}";
            }

            return "All time";
        }
    }

    /// <inheritdoc/>
    protected override string CoversDetail =>
        _report.Filters.Count == 0 ? "All your transactions" : "The transactions you filtered";

    /// <inheritdoc/>
    protected override void ComposeContent(IContainer container)
    {
        container.Column(column =>
        {
            column.Spacing(20);

            if (_report.Filters.Count > 0)
            {
                column.Item().Component(new NotesPanel("Showing only", _report.Filters));
            }

            if (ComposeOther(column))
            {
                return;
            }

            if (_report.Subjects.Count == 0)
            {
                column.Item().EmptyNote("No transactions match these filters.");
                return;
            }

            if (_report.Breakdown == ReportBreakdown.OverTime)
            {
                ComposeOverTime(column, _report.Subjects[0]);
                return;
            }

            ComposeBreakdown(column);
        });
    }

    /// <summary>
    /// Lays out a report that isn't over time, by account or by tag, with its own section.
    /// </summary>
    /// <param name="column">Where it's laid out.</param>
    /// <returns>Whether it was one of them.</returns>
    private bool ComposeOther(ColumnDescriptor column)
    {
        IComponent? section = _report.Breakdown switch
        {
            ReportBreakdown.Trends when _report.Trends is { } trends => new TrendsReportSection(trends),
            ReportBreakdown.Compare when _report.Comparison is { } comparison =>
                new ComparisonReportSection(comparison),
            ReportBreakdown.NeedsAndWants when _report.Groups is { } groups => new NeedsAndWantsReportSection(groups),
            ReportBreakdown.Places when _report.Places is { } places => new PlacesReportSection(places),
            ReportBreakdown.Calendar when _report.Calendar is { } calendar =>
                new SpendingCalendarReportSection(calendar),
            ReportBreakdown.Inflation when _report.Inflation is { } inflation =>
                new InflationReportSection(inflation),
            _ => null
        };

        if (section is null)
        {
            return false;
        }

        column.Item().Component(section);

        return true;
    }

    /// <summary>
    /// Lays out the report over time, its totals then each year.
    /// </summary>
    /// <param name="column">Where it's laid out.</param>
    /// <param name="everything">Every account together.</param>
    private static void ComposeOverTime(ColumnDescriptor column, ReportRow everything)
    {
        string counted = $"{TransactionCount(everything.TotalTransactions)}. Moves between your own accounts or your " +
                         "household aren't counted.";

        column.Item().Component(new InOutSummary(everything.TotalIn, -everything.TotalOut, "Net", [counted]));

        foreach (ReportRow year in NewestFirst(everything.Periods))
        {
            column.Item().EnsureSpace(HeadingAndChart)
                .Component(new PdfSection(year.Title, Totals(year), x => ComposeYear(x, year)));
        }
    }

    /// <summary>
    /// Lays out the report by account or tag, a table of each then each in turn.
    /// </summary>
    /// <param name="column">Where it's laid out.</param>
    private void ComposeBreakdown(ColumnDescriptor column)
    {
        bool byAccount = _report.Breakdown == ReportBreakdown.ByAccount;

        string caption = byAccount
            ? "Moves between your own accounts are counted, as each account sees them"
            : "A transaction with more than one tag counts towards each, moves between your own accounts aren't";

        column.Item().Component(new PdfSection(byAccount ? "Accounts" : "Tags", caption, ComposeSubjectTable));

        foreach (ReportRow subject in _report.Subjects)
        {
            column.Item().EnsureSpace(HeadingAndChart + 40)
                .Component(new PdfSection(subject.Title, Totals(subject), x => ComposeSubject(x, subject)));
        }
    }

    /// <summary>
    /// A table of each account or tag's totals.
    /// </summary>
    /// <param name="container">Where it's laid out.</param>
    private void ComposeSubjectTable(IContainer container)
    {
        string nameHeader = _report.Breakdown == ReportBreakdown.ByAccount ? "Account" : "Tag";
        List<TotalsTableRow> rows = _report.Subjects.Select(static x => TableRow(x, detail: null)).ToList();
        container.Component(new TotalsTable(nameHeader, rows));
    }

    /// <summary>
    /// Lays out an account or tag, each year newest first.
    /// </summary>
    /// <param name="container">Where it's laid out.</param>
    /// <param name="subject">The account or tag.</param>
    private static void ComposeSubject(IContainer container, ReportRow subject)
    {
        container.Column(column =>
        {
            column.Spacing(16);
            foreach (ReportRow year in NewestFirst(subject.Periods))
            {
                column.Item().EnsureSpace(HeadingAndChart).Column(block =>
                {
                    block.Item().Text(year.Title).FontSize(10).SemiBold();
                    block.Item().Text(Totals(year)).FontSize(SmallSize).FontColor(TextSecondary);
                    block.Item().PaddingTop(6).Element(x => ComposeYear(x, year));
                });
            }
        });
    }

    /// <summary>
    /// The year's twelve months as a chart, then those with transactions in a table.
    /// </summary>
    /// <param name="container">Where it's laid out.</param>
    /// <param name="year">The year's line.</param>
    private static void ComposeYear(IContainer container, ReportRow year)
    {
        List<InOutChartBar> bars = year.Periods
            .Select(static x => new InOutChartBar(x.Label, x.TotalIn, -x.TotalOut))
            .ToList();

        List<TotalsTableRow> months = year.Periods
            .Where(static x => x.TotalTransactions > 0)
            .Select(static x => TableRow(x, x.Dates))
            .ToList();

        container.Column(column =>
        {
            column.Item().ShowEntire().Component(new InOutChart(bars));
            column.Item().PaddingTop(10).Component(new TotalsTable("Month", months));
        });
    }

    /// <param name="row">The report's line.</param>
    /// <param name="detail">Under the name, e.g. a pay period's dates, none when null.</param>
    private static TotalsTableRow TableRow(ReportRow row, string? detail) =>
        new(row.Title, detail, row.TotalTransactions, row.TotalIn, -row.TotalOut);

    /// <summary>
    /// e.g. £2,450.00 in, £1,984.37 out, 128 transactions.
    /// </summary>
    /// <param name="row">The report's line.</param>
    private static string Totals(ReportRow row) =>
        $"{Money(row.TotalIn)} in, {Money(-row.TotalOut)} out, {TransactionCount(row.TotalTransactions)}";

    /// <summary>
    /// The years with transactions, newest first.
    /// </summary>
    /// <param name="years">The years, oldest first.</param>
    private static IEnumerable<ReportRow> NewestFirst(IReadOnlyList<ReportRow> years) =>
        years.Where(static x => x.TotalTransactions > 0).Reverse();
}
