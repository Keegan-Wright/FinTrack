using FinanceTracker.Contracts.Places;
using FinanceTracker.Infrastructure.Exports.Pdf;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;
using static FinanceTracker.Infrastructure.Exports.Pdf.PdfFormat;
using static FinanceTracker.Infrastructure.Exports.Pdf.PdfTheme;

namespace FinanceTracker.Infrastructure.Exports.Reports;

/// <summary>
/// The places report. What was spent at each place, the most first, with how often and how much a visit.
/// </summary>
/// <param name="places">Where the money was spent.</param>
internal sealed class PlacesReportSection(PlacesReport places) : IComponent
{
    private const float AmountWidth = 70;

    /// <inheritdoc/>
    public void Compose(IContainer container)
    {
        if (places.Places.Count == 0)
        {
            container.EmptyNote("No spending matches these filters.");

            return;
        }

        decimal spent = places.Places.Sum(static x => x.Spent);
        int visits = places.Places.Sum(static x => x.Visits);

        string caption = $"{Money(spent)} at {Count(places.Places.Count, "place")} over " +
                         $"{Count(visits, "visit")}, the most spent first";

        container.Component(new PdfSection("Places", caption, ComposeTable));
    }

    /// <summary>
    /// Each place's visits, what a visit costs and what was spent there.
    /// </summary>
    /// <param name="container">Where it's laid out.</param>
    private void ComposeTable(IContainer container)
    {
        container.Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn(3);
                columns.ConstantColumn(AmountWidth);
                columns.ConstantColumn(AmountWidth);
            });

            table.Header(header =>
            {
                header.Cell().TableHeaderCell("Place");
                header.Cell().TableHeaderCell("A visit", alignRight: true);
                header.Cell().TableHeaderCell("Spent", alignRight: true);
            });

            foreach (PlaceSummary place in places.Places)
            {
                table.Cell().TableCell().Column(cell =>
                {
                    cell.Item().Text(place.Name);
                    cell.Item().Text(ReportWords.Visits(place)).FontSize(SmallSize).FontColor(TextSecondary);
                });
                table.Cell().TableCell().AlignRight().Text(Money(place.Average)).FontColor(TextSecondary);
                table.Cell().TableCell().AlignRight().Text(Money(place.Spent));
            }
        });
    }

    /// <summary>
    /// e.g. <c>1 place</c> or <c>12 visits</c>.
    /// </summary>
    /// <param name="count">How many.</param>
    /// <param name="noun">What they are, singular.</param>
    private static string Count(int count, string noun)
    {
        if (count == 1)
        {
            return $"1 {noun}";
        }

        return $"{count.ToString("N0", Culture)} {noun}s";
    }
}
