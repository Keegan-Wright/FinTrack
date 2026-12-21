using FinanceTracker.Contracts.Reviews;
using FinanceTracker.Infrastructure.Exports.Pdf;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;
using static FinanceTracker.Infrastructure.Exports.Pdf.PdfFormat;
using static FinanceTracker.Infrastructure.Exports.Pdf.PdfTheme;

namespace FinanceTracker.Infrastructure.Reviews;

/// <summary>
/// A monthly review as a PDF, downloaded from the review page or attached when it's emailed.
/// </summary>
public sealed class ReviewDocument : FinTrackDocument
{
    private readonly MonthlyReview _review;
    private readonly TimeZoneInfo _timeZone;

    /// <param name="review">The review.</param>
    /// <param name="madeOn">The day it's made.</param>
    /// <param name="timeZone">Where the user is, for the transactions' days.</param>
    public ReviewDocument(MonthlyReview review, DateOnly madeOn, TimeZoneInfo timeZone)
        : base(madeOn)
    {
        _review = review;
        _timeZone = timeZone;
    }

    /// <inheritdoc/>
    protected override string Title => $"Review of {_review.Month.ToString("MMMM yyyy", Culture)}";

    /// <inheritdoc/>
    protected override string Covers => DateRange(_review.Start, _review.End);

    /// <inheritdoc/>
    protected override string CoversDetail =>
        _review.FromPayDay ? "Pay day to pay day, all accounts" : "Calendar month, all accounts";

    /// <inheritdoc/>
    protected override void ComposeContent(IContainer container)
    {
        container.Column(column =>
        {
            column.Spacing(20);

            column.Item().Element(ComposeSummary);
            column.Item().Component(new PdfSection("Worth a look", "Spending well away from your 6 month average",
                ComposeWorthALook));

            if (_review.Budgets.Count > 0)
            {
                column.Item().Component(new PdfSection("Budgets", ReviewWording.BudgetsLeft(_review.BudgetsLeft),
                    ComposeBudgets));
            }

            if (_review.OneOffBudgets.Count > 0)
            {
                column.Item().Component(new PdfSection("Trips and projects",
                    "Ended in this period, over all their days",
                    ComposeOneOffBudgets));
            }

            if (_review.Goals.Count > 0 || _review.Debts.Count > 0)
            {
                column.Item().Component(new PdfSection("Savings goals and debts", null, ComposeGoalsAndDebts));
            }

            if (_review.Bills.Count > 0)
            {
                column.Item().Component(new PdfSection("Bills", "Bills that started, changed price or ended",
                    ComposeBills));
            }

            column.Item().Component(new PdfSection("Biggest spending", "The five biggest amounts spent",
                ComposeBiggest));
        });
    }

    /// <summary>
    /// Money in and out, and how they compare.
    /// </summary>
    private void ComposeSummary(IContainer container) =>
        container.Component(new InOutSummary(_review.MoneyIn, _review.MoneyOut, "Left over", SummaryNotes()));

    /// <summary>
    /// What the summary says beside the figures.
    /// </summary>
    private List<string> SummaryNotes()
    {
        List<string> notes = [];

        if (_review.IsCurrent)
        {
            notes.Add($"So far, the period runs until {LongDate(_review.End)}.");
        }

        notes.Add($"Money in: {ReviewWording.Compared(_review.PreviousIn, _review.AverageIn)}.");
        notes.Add($"Money out: {ReviewWording.Compared(_review.PreviousOut, _review.AverageOut)}.");

        if (ReviewWording.NetWorthChange(_review.NetWorthStart, _review.NetWorthEnd) is { } netWorth)
        {
            notes.Add($"Net worth {Money(_review.NetWorthEnd ?? 0)}. {netWorth}.");
        }

        return notes;
    }

    /// <summary>
    /// The categories spent on well above or below usual.
    /// </summary>
    private void ComposeWorthALook(IContainer container)
    {
        if (_review.WorthALook.Count == 0)
        {
            container.EmptyNote("Nothing stood out. Your spending was close to usual.");

            return;
        }

        container.Column(column =>
        {
            column.Spacing(5);
            foreach (ReviewHighlight highlight in _review.WorthALook)
            {
                column.Item().Text(ReviewWording.Highlight(highlight));
            }
        });
    }

    /// <summary>
    /// Each budget's spending against what it had.
    /// </summary>
    private void ComposeBudgets(IContainer container) => container.Table(table =>
    {
        table.ColumnsDefinition(columns =>
        {
            columns.RelativeColumn(3);
            columns.RelativeColumn(3);
            columns.ConstantColumn(70);
            columns.ConstantColumn(70);
            columns.ConstantColumn(70);
        });

        table.Header(header =>
        {
            header.Cell().TableHeaderCell("Budget");
            header.Cell().TableHeaderCell("");
            header.Cell().TableHeaderCell("Available", alignRight: true);
            header.Cell().TableHeaderCell("Spent", alignRight: true);
            header.Cell().TableHeaderCell("Left", alignRight: true);
        });

        foreach (ReviewBudget budget in _review.Budgets)
        {
            decimal share = budget.Available <= 0 ? 1 : budget.Spent / budget.Available;
            string colour = budget.Left < 0 ? MoneyOut : Primary;
            table.Cell().TableCell().Text(budget.Name);
            table.Cell().TableCell().AlignMiddle().Component(new ProgressBar(share, colour));
            table.Cell().TableCell().AlignRight().Text(Money(budget.Available));
            table.Cell().TableCell().AlignRight().Text(Money(budget.Spent));

            table.Cell().TableCell().AlignRight().Text(Money(budget.Left))
                .FontColor(budget.Left < 0 ? MoneyOut : TextPrimary);
        }
    });

    /// <summary>
    /// The one-off budgets that ended and how each went.
    /// </summary>
    private void ComposeOneOffBudgets(IContainer container)
    {
        List<OneOffBudgetsTableRow> rows =
        [
            .. _review.OneOffBudgets.Select(static x =>
                new OneOffBudgetsTableRow(x.Name, x.StartsOn, x.EndsOn, x.Total, x.Spent, x.Left))
        ];

        container.Component(new OneOffBudgetsTable(rows));
    }

    /// <summary>
    /// What went into each goal and off each debt.
    /// </summary>
    private void ComposeGoalsAndDebts(IContainer container) => container.Column(column =>
    {
        column.Spacing(8);

        foreach (ReviewGoal goal in _review.Goals)
        {
            decimal? share = goal.Target > 0 ? goal.Saved / goal.Target : null;
            column.Item().Component(new LabelledProgress(goal.Name, ReviewWording.Goal(goal), share, Primary));
        }

        foreach (ReviewDebt debt in _review.Debts)
        {
            column.Item().Component(new LabelledProgress(debt.Name, ReviewWording.Debt(debt), null, Info));
        }
    });

    /// <summary>
    /// The bills that changed.
    /// </summary>
    private void ComposeBills(IContainer container) => container.Column(column =>
    {
        column.Spacing(5);
        foreach (ReviewBillChange change in _review.Bills)
        {
            column.Item().Text(text =>
            {
                text.Span(change.Name).SemiBold();
                text.Span($"  {ReviewWording.BillChange(change)}").FontColor(TextSecondary);
            });
        }
    });

    /// <summary>
    /// The biggest amounts spent.
    /// </summary>
    private void ComposeBiggest(IContainer container)
    {
        if (_review.Biggest.Count == 0)
        {
            container.EmptyNote("No spending in this period.");

            return;
        }

        container.Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.ConstantColumn(50);
                columns.RelativeColumn(4);
                columns.RelativeColumn(3);
                columns.ConstantColumn(70);
            });

            table.Header(header =>
            {
                header.Cell().TableHeaderCell("Date");
                header.Cell().TableHeaderCell("Description");
                header.Cell().TableHeaderCell("Account");
                header.Cell().TableHeaderCell("Amount", alignRight: true);
            });

            foreach (ReviewTransaction transaction in _review.Biggest)
            {
                DateOnly day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(
                    DateTime.SpecifyKind(transaction.On, DateTimeKind.Utc), _timeZone));
                table.Cell().TableCell().Text(ShortDate(day));
                table.Cell().TableCell().Text(transaction.Description);
                table.Cell().TableCell().Text(transaction.AccountName);
                table.Cell().TableCell().AlignRight().Text(Money(transaction.Amount)).FontColor(MoneyOut);
            }
        });
    }
}
