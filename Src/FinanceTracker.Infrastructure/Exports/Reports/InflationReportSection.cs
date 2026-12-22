using FinanceTracker.Contracts.Reports.Inflation;
using FinanceTracker.Infrastructure.Exports.Pdf;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;
using static FinanceTracker.Infrastructure.Exports.Pdf.PdfTheme;

namespace FinanceTracker.Infrastructure.Exports.Reports;

/// <summary>
/// The inflation report. A headline each for bills, places and tags against a year earlier, then what's behind each.
/// </summary>
/// <param name="report">What the user pays and paid.</param>
internal sealed class InflationReportSection(InflationReport report) : IComponent
{
    private const float ChangeWidth = 75;

    /// <inheritdoc/>
    public void Compose(IContainer container)
    {
        if (!report.CanCompare)
        {
            container.EmptyNote(InflationWording.NotEnoughHistory(report));

            return;
        }

        container.Column(column =>
        {
            column.Spacing(20);
            column.Item().Component(new PdfSection("Against a year earlier", InflationWording.Dates(report),
                ComposeHeadlines));

            column.Item().Component(new PdfSection("Bills", InflationWording.BillsCaption, ComposeBills));
            ComposeOtherBills(column, "Bills first paid since", report.NewBills);
            ComposeOtherBills(column, "Bills no longer paid", report.EndedBills);

            column.Item().Component(new PdfSection("Places", InflationWording.PlacesCaption, ComposePlaces));
            column.Item().Component(new PdfSection("Tags", InflationWording.TagsCaption, ComposeTags));
        });
    }

    /// <summary>
    /// The three headlines, and what they are.
    /// </summary>
    /// <param name="container">Where it's laid out.</param>
    private void ComposeHeadlines(IContainer container)
    {
        container.Column(column =>
        {
            column.Item().Element(x => ComposeTable(x, "Headline", Headlines()));
            column.Item().PaddingTop(8).Text(InflationWording.About).FontSize(SmallSize).FontColor(TextSecondary);
            if (InflationWording.Shortened(report) is { } shortened)
            {
                column.Item().Text(shortened).FontSize(SmallSize).FontColor(TextSecondary);
            }
        });
    }

    /// <summary>
    /// The headlines there are, with the amounts behind them.
    /// </summary>
    private List<(string Name, string Detail, InflationFigure Figure)> Headlines()
    {
        List<(string Name, string Detail, InflationFigure Figure)> headlines = [];

        if (report.Bills is { } bills)
        {
            headlines.Add(("Bills", $"{InflationWording.Amounts(bills)} a year", bills));
        }

        if (report.Places is { } places)
        {
            headlines.Add(("Places", $"{InflationWording.Amounts(places)} for the same visits", places));
        }

        if (report.Tags is { } tags)
        {
            headlines.Add(("Tags", $"{InflationWording.Amounts(tags)} spent", tags));
        }

        return headlines;
    }

    /// <summary>
    /// The bills paid in both periods.
    /// </summary>
    /// <param name="container">Where it's laid out.</param>
    private void ComposeBills(IContainer container)
    {
        if (report.BillPrices.Count == 0)
        {
            container.EmptyNote(InflationWording.NoBills);

            return;
        }

        ComposeTable(container, "Bill",
            report.BillPrices.Select(static x => (x.Name, InflationWording.Prices(x), (InflationFigure)x)));
    }

    /// <summary>
    /// The places visited often enough in both periods.
    /// </summary>
    /// <param name="container">Where it's laid out.</param>
    private void ComposePlaces(IContainer container)
    {
        if (report.PlacePrices.Count == 0)
        {
            container.EmptyNote(InflationWording.NoPlaces);

            return;
        }

        ComposeTable(container, "Place",
            report.PlacePrices.Select(static x => (x.Name, InflationWording.Prices(x), (InflationFigure)x)));
    }

    /// <summary>
    /// The tags spent on in both periods.
    /// </summary>
    /// <param name="container">Where it's laid out.</param>
    private void ComposeTags(IContainer container)
    {
        if (report.TagSpending.Count == 0)
        {
            container.EmptyNote(InflationWording.NoTags);

            return;
        }

        ComposeTable(container, "Tag",
            report.TagSpending.Select(static x => (x.Tag, InflationWording.Amounts(x), (InflationFigure)x)));
    }

    /// <summary>
    /// The bills only paid in one period, nothing when there are none.
    /// </summary>
    /// <param name="column">Where it's laid out.</param>
    /// <param name="title">Why they aren't compared.</param>
    /// <param name="bills">The bills.</param>
    private static void ComposeOtherBills(ColumnDescriptor column, string title, IList<InflationOtherBill> bills)
    {
        if (bills.Count == 0)
        {
            return;
        }

        column.Item().Component(new PdfSection(title, caption: null, container => container.Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn();
                columns.RelativeColumn();
            });

            table.Header(header =>
            {
                header.Cell().TableHeaderCell("Bill");
                header.Cell().TableHeaderCell("Last payment", alignRight: true);
            });

            foreach (InflationOtherBill bill in bills)
            {
                table.Cell().TableCell().Text(bill.Name);
                table.Cell().TableCell().AlignRight().Text(InflationWording.Price(bill)).FontColor(TextSecondary);
            }
        })));
    }

    /// <summary>
    /// A table of names, their amounts under them and how much more or less they cost.
    /// </summary>
    /// <param name="container">Where it's laid out.</param>
    /// <param name="nameHeader">What the names are.</param>
    /// <param name="rows">The rows.</param>
    private static void ComposeTable(IContainer container, string nameHeader,
        IEnumerable<(string Name, string Detail, InflationFigure Figure)> rows)
    {
        container.Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn();
                columns.ConstantColumn(ChangeWidth);
            });

            table.Header(header =>
            {
                header.Cell().TableHeaderCell(nameHeader);
                header.Cell().TableHeaderCell("Change", alignRight: true);
            });

            foreach ((string name, string detail, InflationFigure figure) in rows)
            {
                table.Cell().TableCell().Column(cell =>
                {
                    cell.Item().Text(name);
                    cell.Item().Text(detail).FontSize(SmallSize).FontColor(TextSecondary);
                });
                table.Cell().TableCell().AlignRight().Text(InflationWording.Change(figure))
                    .FontColor(ChangeColour(figure));
            }
        });
    }

    /// <summary>
    /// Costing more in the money out colour, less in the money in colour.
    /// </summary>
    /// <param name="figure">What it cost and costs.</param>
    private static string ChangeColour(InflationFigure figure)
    {
        if (figure.ChangePercent > 0)
        {
            return MoneyOut;
        }

        if (figure.ChangePercent < 0)
        {
            return MoneyIn;
        }

        return TextSecondary;
    }
}
