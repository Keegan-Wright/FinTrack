using FinanceTracker.Contracts.Reports.Inflation;
using FinanceTracker.Contracts.Reviews;
using FinanceTracker.Infrastructure.Exports.Pdf;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;
using static FinanceTracker.Infrastructure.Exports.Pdf.PdfFormat;
using static FinanceTracker.Infrastructure.Exports.Pdf.PdfTheme;

namespace FinanceTracker.Infrastructure.Reviews;

/// <summary>
/// A year in review as a PDF, downloaded from the year in review page or attached when it's emailed.
/// </summary>
public sealed class YearReviewDocument : FinTrackDocument
{
    private readonly YearInReview _year;

    /// <param name="year">The year in review.</param>
    /// <param name="madeOn">The day it's made.</param>
    public YearReviewDocument(YearInReview year, DateOnly madeOn)
        : base(madeOn)
    {
        _year = year;
    }

    /// <inheritdoc/>
    protected override string Title => ReviewWording.YearTitle(_year);

    /// <inheritdoc/>
    protected override string Covers => DateRange(_year.Start, _year.End);

    /// <inheritdoc/>
    protected override string CoversDetail =>
        _year.IsTaxYear ? "UK tax year, all accounts" : "Calendar year, all accounts";

    /// <inheritdoc/>
    protected override void ComposeContent(IContainer container)
    {
        container.Column(column =>
        {
            column.Spacing(20);

            column.Item().Element(ComposeSummary);
            column.Item().Component(new PdfSection("Month by month", BiggestMonthCaption(), ComposeMonths));

            if (_year.BiggestCategories.Count > 0)
            {
                column.Item().Component(new PdfSection("Biggest categories", "Where most of your money went",
                    ComposeCategories));
            }

            if (_year.NetWorth.Count > 0)
            {
                column.Item().Component(new PdfSection("Net worth", "At the end of each month", ComposeNetWorth));
            }

            if (_year.OneOffBudgets.Count > 0)
            {
                column.Item().Component(new PdfSection("Trips and projects", "Ended in this year, over all their days",
                    ComposeOneOffBudgets));
            }

            if (_year.AssetCosts.Count > 0)
            {
                column.Item().ShowEntire().Component(new PdfSection("Running costs", "What your assets cost to own",
                    ComposeAssetCosts));
            }

            if (_year.GoalsReached.Count > 0 || _year.DebtsCleared.Count > 0)
            {
                // A short list, kept whole rather than split over a page
                column.Item().ShowEntire().Component(new PdfSection("Goals reached and debts paid off", null,
                    ComposeGoalsAndDebts));
            }
        });
    }

    /// <summary>
    /// Money in and out over the year.
    /// </summary>
    private void ComposeSummary(IContainer container) =>
        container.Component(new InOutSummary(_year.MoneyIn, _year.MoneyOut, "Left over", SummaryNotes()));

    /// <summary>
    /// What the summary says beside the figures.
    /// </summary>
    private List<string> SummaryNotes()
    {
        List<string> notes = [];

        if (_year.IsCurrent)
        {
            notes.Add($"So far, the year runs until {LongDate(_year.End)}.");
        }

        if (_year.Subscriptions > 0)
        {
            notes.Add($"{Money(_year.Subscriptions)} went on subscriptions.");
        }

        if (InflationWording.InReview(_year.Inflation) is { } inflation)
        {
            notes.Add($"{inflation}.");
        }

        if (_year.NetWorth.Count > 0)
        {
            decimal start = _year.NetWorth[0].NetWorth;
            decimal end = _year.NetWorth[^1].NetWorth;

            if (ReviewWording.NetWorthChange(start, end) is { } netWorth)
            {
                notes.Add($"Net worth {Money(end)}. {netWorth}.");
            }
        }

        return notes;
    }

    /// <summary>
    /// e.g. <c>Most went out in March</c>, nothing without spending.
    /// </summary>
    private string? BiggestMonthCaption()
    {
        if (_year.BiggestMonth is not { } month)
        {
            return null;
        }

        return $"Most went out in {month.ToString("MMMM", Culture)}";
    }

    /// <summary>
    /// Each month's money in and out.
    /// </summary>
    private void ComposeMonths(IContainer container)
    {
        if (_year.Months.Count == 0)
        {
            container.EmptyNote("Nothing in this year yet.");

            return;
        }

        container.Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn(3);
                columns.ConstantColumn(80);
                columns.ConstantColumn(80);
                columns.ConstantColumn(80);
            });

            table.Header(header =>
            {
                header.Cell().TableHeaderCell("Month");
                header.Cell().TableHeaderCell("In", alignRight: true);
                header.Cell().TableHeaderCell("Out", alignRight: true);
                header.Cell().TableHeaderCell("Left over", alignRight: true);
            });

            foreach (ReviewMonthTotal month in _year.Months)
            {
                decimal leftOver = month.MoneyIn - month.MoneyOut;
                table.Cell().TableCell().Text(month.Month.ToString("MMMM yyyy", Culture));
                table.Cell().TableCell().AlignRight().Text(Money(month.MoneyIn)).FontColor(MoneyIn);
                table.Cell().TableCell().AlignRight().Text(Money(month.MoneyOut)).FontColor(MoneyOut);
                table.Cell().TableCell().AlignRight().Text(Money(leftOver))
                    .FontColor(leftOver < 0 ? MoneyOut : TextPrimary);
            }
        });
    }

    /// <summary>
    /// The categories most was spent on, each with its share of the biggest.
    /// </summary>
    private void ComposeCategories(IContainer container) => container.Table(table =>
    {
        decimal most = _year.BiggestCategories.Max(static x => x.Spent);

        table.ColumnsDefinition(columns =>
        {
            columns.RelativeColumn(3);
            columns.RelativeColumn(3);
            columns.ConstantColumn(80);
        });

        table.Header(header =>
        {
            header.Cell().TableHeaderCell("Category");
            header.Cell().TableHeaderCell("");
            header.Cell().TableHeaderCell("Spent", alignRight: true);
        });

        foreach (ReviewCategory category in _year.BiggestCategories)
        {
            decimal share = most <= 0 ? 0 : category.Spent / most;
            table.Cell().TableCell().Text(category.Category);
            table.Cell().TableCell().AlignMiddle().Component(new ProgressBar(share, Primary));
            table.Cell().TableCell().AlignRight().Text(Money(category.Spent));
        }
    });

    /// <summary>
    /// Net worth at the end of each month.
    /// </summary>
    private void ComposeNetWorth(IContainer container) => container.Table(table =>
    {
        table.ColumnsDefinition(columns =>
        {
            columns.RelativeColumn(3);
            columns.ConstantColumn(100);
        });

        table.Header(header =>
        {
            header.Cell().TableHeaderCell("Month end");
            header.Cell().TableHeaderCell("Net worth", alignRight: true);
        });

        foreach (ReviewNetWorthPoint point in _year.NetWorth)
        {
            table.Cell().TableCell().Text(LongDate(point.Date));
            table.Cell().TableCell().AlignRight().Text(Money(point.NetWorth));
        }
    });

    /// <summary>
    /// The one-off budgets that ended and how each went.
    /// </summary>
    private void ComposeOneOffBudgets(IContainer container)
    {
        List<OneOffBudgetsTableRow> rows =
        [
            .. _year.OneOffBudgets.Select(static x =>
                new OneOffBudgetsTableRow(x.Name, x.StartsOn, x.EndsOn, x.Total, x.Spent, x.Left))
        ];

        container.Component(new OneOffBudgetsTable(rows));
    }

    /// <summary>
    /// What each asset cost to own.
    /// </summary>
    private void ComposeAssetCosts(IContainer container) => container.Table(table =>
    {
        table.ColumnsDefinition(columns =>
        {
            columns.RelativeColumn(3);
            columns.ConstantColumn(100);
        });

        table.Header(header =>
        {
            header.Cell().TableHeaderCell("Asset");
            header.Cell().TableHeaderCell("Cost", alignRight: true);
        });

        foreach (ReviewAssetCost asset in _year.AssetCosts)
        {
            table.Cell().TableCell().Text(asset.Name);
            table.Cell().TableCell().AlignRight().Text(Money(asset.Total));
        }
    });

    /// <summary>
    /// The goals reached and debts paid off.
    /// </summary>
    private void ComposeGoalsAndDebts(IContainer container) => container.Column(column =>
    {
        column.Spacing(5);
        foreach (string goal in _year.GoalsReached)
        {
            column.Item().Text(text =>
            {
                text.Span(goal).SemiBold();
                text.Span("  Goal reached").FontColor(TextSecondary);
            });
        }

        foreach (string debt in _year.DebtsCleared)
        {
            column.Item().Text(text =>
            {
                text.Span(debt).SemiBold();
                text.Span("  Paid off").FontColor(TextSecondary);
            });
        }
    });
}
