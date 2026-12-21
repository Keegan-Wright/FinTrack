using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Infrastructure.Exports.Pdf;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;
using static FinanceTracker.Infrastructure.Exports.Pdf.PdfFormat;
using static FinanceTracker.Infrastructure.Exports.Pdf.PdfTheme;

namespace FinanceTracker.Infrastructure.NetWorth;

/// <summary>
/// The net worth page as a PDF. Today's figures, the value at the end of each month over the range, what makes it up
/// and what's in other currencies.
/// </summary>
public sealed class NetWorthDocument : FinTrackDocument
{
    private const float AmountWidth = 100;
    private const float KindWidth = 70;

    private readonly NetWorthHistory _history;

    /// <param name="history">The net worth over the range chosen.</param>
    /// <param name="madeOn">The day it's made.</param>
    public NetWorthDocument(NetWorthHistory history, DateOnly madeOn)
        : base(madeOn)
    {
        _history = history;
    }

    /// <inheritdoc/>
    protected override string Title => "Net worth";

    /// <inheritdoc/>
    protected override string Covers
    {
        get
        {
            if (_history.Points.Count == 0)
            {
                return "No history yet";
            }

            return DateRange(_history.Points[0].Date, _history.Points[^1].Date);
        }
    }

    /// <inheritdoc/>
    protected override string CoversDetail => "What you have, less what you owe";

    /// <inheritdoc/>
    protected override void ComposeContent(IContainer container)
    {
        if (_history.Points.Count == 0)
        {
            container.EmptyNote("Your net worth starts building up from your first sync.");

            return;
        }

        NetWorthPoint today = _history.Points[^1];

        container.Column(column =>
        {
            column.Spacing(20);
            column.Item().Element(ComposeSummary);
            column.Item().Component(new PdfSection("Month by month", "At the end of each month", ComposeMonths));

            column.Item().Component(new PdfSection("What makes it up", $"On {LongDate(today.Date)}, largest first",
                x => ComposeItems(x, _history.Breakdown)));

            if (_history.InOtherCurrencies.Count > 0)
            {
                column.Item().ShowEntire().Component(new PdfSection("In other currencies",
                    "Not counted, as they aren't converted", x => ComposeItems(x, _history.InOtherCurrencies)));
            }
        });
    }

    /// <summary>
    /// Today's net worth, assets and liabilities, and how it's changed.
    /// </summary>
    private void ComposeSummary(IContainer container)
    {
        NetWorthPoint today = _history.Points[^1];

        container.Column(column =>
        {
            column.Item().Row(row =>
            {
                row.Spacing(10);
                row.RelativeItem().Component(new SummaryTile("Net worth", today.NetWorth, NetColour(today.NetWorth)));
                row.RelativeItem().Component(new SummaryTile("Assets", today.Assets, TextPrimary));
                row.RelativeItem().Component(new SummaryTile("Liabilities", today.Liabilities, TextPrimary));
            });

            column.Item().PaddingTop(8)
                .Text($"{Change(_history.ChangeThisMonth, "month")} · {Change(_history.ChangeThisYear, "year")}")
                .FontSize(SmallSize).FontColor(TextSecondary);
        });
    }

    /// <summary>
    /// The last value of each month, newest first.
    /// </summary>
    private void ComposeMonths(IContainer container) => container.Table(table =>
    {
        table.ColumnsDefinition(columns =>
        {
            columns.RelativeColumn();
            columns.ConstantColumn(AmountWidth);
            columns.ConstantColumn(AmountWidth);
            columns.ConstantColumn(AmountWidth);
        });

        table.Header(header =>
        {
            header.Cell().TableHeaderCell("Month end");
            header.Cell().TableHeaderCell("Assets", alignRight: true);
            header.Cell().TableHeaderCell("Liabilities", alignRight: true);
            header.Cell().TableHeaderCell("Net worth", alignRight: true);
        });

        foreach (NetWorthPoint point in MonthEnds())
        {
            table.Cell().TableCell().Text(LongDate(point.Date));
            table.Cell().TableCell().AlignRight().Text(Money(point.Assets)).FontColor(TextSecondary);
            table.Cell().TableCell().AlignRight().Text(Money(point.Liabilities)).FontColor(TextSecondary);
            table.Cell().TableCell().AlignRight().Text(Money(point.NetWorth)).SemiBold();
        }
    });

    /// <summary>
    /// The accounts, cards, debts and assets, each with what it adds.
    /// </summary>
    /// <param name="container">Where it's laid out.</param>
    /// <param name="items">What to list.</param>
    private static void ComposeItems(IContainer container, List<NetWorthItem> items) => container.Table(table =>
    {
        table.ColumnsDefinition(columns =>
        {
            columns.RelativeColumn();
            columns.ConstantColumn(KindWidth);
            columns.ConstantColumn(AmountWidth);
        });

        table.Header(header =>
        {
            header.Cell().TableHeaderCell("Name");
            header.Cell().TableHeaderCell("Kind");
            header.Cell().TableHeaderCell("Amount", alignRight: true);
        });

        foreach (NetWorthItem item in items)
        {
            table.Cell().TableCell().Text(item.Name);
            table.Cell().TableCell().Text(item.Kind.ToString()).FontColor(TextSecondary);
            table.Cell().TableCell().AlignRight().Text(Money(item.Amount, item.Currency));
        }
    });

    /// <summary>
    /// The last point of each month, newest first.
    /// </summary>
    private List<NetWorthPoint> MonthEnds() =>
    [
        .. _history.Points
            .GroupBy(static x => (x.Date.Year, x.Date.Month))
            .Select(static x => x.MaxBy(static y => y.Date)!)
            .OrderByDescending(static x => x.Date)
    ];

    /// <summary>
    /// e.g. <c>Up £200.00 this month</c>, or that there's no history to compare.
    /// </summary>
    /// <param name="change">The change, null without the history.</param>
    /// <param name="period">month or year.</param>
    private static string Change(decimal? change, string period)
    {
        if (change is not { } amount)
        {
            return $"No history from before this {period}";
        }

        if (amount == 0)
        {
            return $"No change this {period}";
        }

        string way = amount > 0 ? "Up" : "Down";

        return $"{way} {Money(Math.Abs(amount))} this {period}";
    }
}
