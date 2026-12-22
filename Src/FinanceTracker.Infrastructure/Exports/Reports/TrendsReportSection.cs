using FinanceTracker.Contracts.Reports;
using FinanceTracker.Contracts.Reports.Trends;
using FinanceTracker.Infrastructure.Exports.Pdf;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;
using static FinanceTracker.Infrastructure.Exports.Pdf.PdfFormat;
using static FinanceTracker.Infrastructure.Exports.Pdf.PdfTheme;

namespace FinanceTracker.Infrastructure.Exports.Reports;

/// <summary>
/// The trends report. Each category's last month against its average over the months before, furthest from it
/// first, then the furthest few's months as charts.
/// </summary>
/// <param name="trends">The trends.</param>
internal sealed class TrendsReportSection(CategoryTrendsReport trends) : IComponent
{
    /// <summary>
    /// How many of the categories furthest from their average get a chart.
    /// </summary>
    public const int Charted = 6;

    /// <summary>
    /// Room for a heading and a chart, so a heading at the foot of a page moves over with its chart.
    /// </summary>
    private const float HeadingAndChart = 150;

    private const float AmountWidth = 70;

    /// <inheritdoc/>
    public void Compose(IContainer container)
    {
        if (trends.Months.Count < 2)
        {
            container.EmptyNote("Your dates only cover one month. Choose dates that cover two or more to see trends.");

            return;
        }

        if (trends.Categories.Count == 0)
        {
            container.EmptyNote("No spending matches these filters.");

            return;
        }

        ReportPeriod latest = trends.Months[^1];
        string monthsBefore = ReportWords.MonthsBefore(trends.AverageMonths);

        container.Column(column =>
        {
            column.Spacing(20);
            column.Item().Component(new PdfSection($"{ReportWords.MonthName(latest)} against average",
                $"Furthest from the average of {monthsBefore} first", ComposeTable));

            foreach (CategoryTrendLine line in trends.Categories.Take(Charted))
            {
                column.Item().EnsureSpace(HeadingAndChart).Component(new PdfSection(line.Category,
                    $"Spent each month, and the average of {monthsBefore} it", x => ComposeChart(x, line)));
            }
        });
    }

    /// <summary>
    /// Each category's last month, its average and how far apart they are.
    /// </summary>
    /// <param name="container">Where it's laid out.</param>
    private void ComposeTable(IContainer container)
    {
        container.Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn(3);
                columns.RelativeColumn(3);
                columns.ConstantColumn(AmountWidth);
                columns.ConstantColumn(AmountWidth);
            });

            table.Header(header =>
            {
                header.Cell().TableHeaderCell("Category");
                header.Cell().TableHeaderCell("Against average");
                header.Cell().TableHeaderCell("Spent", alignRight: true);
                header.Cell().TableHeaderCell("Average", alignRight: true);
            });

            foreach (CategoryTrendLine line in trends.Categories)
            {
                table.Cell().TableCell().Text(line.Category);
                table.Cell().TableCell().Text(ReportWords.AgainstAverage(line)).FontColor(ChangeColour(line));
                table.Cell().TableCell().AlignRight().Text(Money(line.Spent[^1]));
                table.Cell().TableCell().AlignRight().Text(Money(line.Average[^1] ?? 0m)).FontColor(TextSecondary);
            }
        });
    }

    /// <summary>
    /// A category's months as bars, with the average marked across each.
    /// </summary>
    /// <param name="container">Where it's laid out.</param>
    /// <param name="line">The category's trend.</param>
    private void ComposeChart(IContainer container, CategoryTrendLine line)
    {
        List<AmountChartBar> bars = trends.Months
            .Select((month, index) => new AmountChartBar(ReportWords.ShortMonthName(month.Year, month.MonthNumber),
                line.Spent[index], line.Average[index]))
            .ToList();

        container.Component(new AmountChart(bars, MoneyOut, "Spent"));
    }

    /// <summary>
    /// Above average in the money out colour, below it in the money in colour.
    /// </summary>
    /// <param name="line">The category's trend.</param>
    private static string ChangeColour(CategoryTrendLine line)
    {
        if (line.Change > 0)
        {
            return MoneyOut;
        }

        if (line.Change < 0)
        {
            return MoneyIn;
        }

        return TextSecondary;
    }
}
