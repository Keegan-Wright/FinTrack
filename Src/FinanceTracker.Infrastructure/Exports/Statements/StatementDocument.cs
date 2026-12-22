using System.Globalization;
using FinanceTracker.Contracts.Bills;
using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.Debts;
using FinanceTracker.Contracts.Money;
using FinanceTracker.Contracts.Reports.Category;
using FinanceTracker.Contracts.SavingsGoals;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Infrastructure.Exports.Pdf;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;
using static FinanceTracker.Infrastructure.Exports.Pdf.PdfFormat;
using static FinanceTracker.Infrastructure.Exports.Pdf.PdfTheme;

namespace FinanceTracker.Infrastructure.Exports.Statements;

/// <summary>
/// Lays a <see cref="Statement"/> out. A summary of money in and out, spending by tag, bills, budgets, one-off
/// budgets, savings goals and debts, then every transaction from a new page.
/// </summary>
public sealed class StatementDocument : FinTrackDocument
{
    private readonly Statement _statement;
    private readonly TimeZoneInfo _timeZone;

    /// <param name="statement">The statement to print.</param>
    /// <param name="timeZone">Where the user is, for the transactions' times.</param>
    public StatementDocument(Statement statement, TimeZoneInfo timeZone)
        : base(statement.MadeOn)
    {
        _statement = statement;
        _timeZone = timeZone;
    }

    /// <inheritdoc/>
    protected override string Title => $"Statement for {_statement.Month.ToString("MMMM yyyy", Culture)}";

    /// <inheritdoc/>
    protected override string Covers => DateRange(_statement.Start, _statement.End);

    /// <inheritdoc/>
    protected override string CoversDetail =>
        _statement.FromPayDay ? "Pay day to pay day, all accounts" : "Calendar month, all accounts";

    /// <inheritdoc/>
    protected override void ComposeContent(IContainer container)
    {
        container.Column(column =>
        {
            column.Spacing(20);

            column.Item().Element(ComposeSummary);
            column.Item().Component(new PdfSection("Spending by tag",
                "A transaction with more than one tag counts towards each, and spending with none is Untagged",
                ComposeTags));
            column.Item().Component(new PdfSection("Bills", BillsCaption(), ComposeBills));
            column.Item().Component(new PdfSection("Budgets",
                $"Not in a budget: {Money(_statement.Budgets.Unbudgeted)}", ComposeBudgets));

            if (_statement.OneOffBudgets.Count > 0)
            {
                column.Item().Component(new PdfSection("Trips and projects",
                    $"Over all their days, as they stand on {LongDate(MadeOn)}", ComposeOneOffBudgets));
            }

            if (_statement.SavingsGoals.Count > 0 || _statement.Debts.Count > 0)
            {
                column.Item().Component(new PdfSection("Savings goals and debts",
                    $"As they stand on {LongDate(MadeOn)}", ComposeGoalsAndDebts));
            }

            column.Item().PageBreak();
            column.Item().Component(new PdfSection("Transactions",
                $"{TransactionCount(_statement.Transactions.Count)} across all your accounts, oldest first",
                ComposeTransactions));
        });
    }

    /// <summary>
    /// The month's money in, out and what's left over.
    /// </summary>
    /// <param name="container">Where it's laid out.</param>
    private void ComposeSummary(IContainer container)
    {
        decimal moneyIn = _statement.Totals.TotalIn;
        decimal moneyOut = -_statement.Totals.TotalOut;
        container.Component(new InOutSummary(moneyIn, moneyOut, "Left over", SummaryNotes().ToList()));
    }

    /// <summary>
    /// The notes under the summary, such as the period still running.
    /// </summary>
    private IEnumerable<string> SummaryNotes()
    {
        if (_statement.IsCurrent)
        {
            yield return $"So far, the period runs until {LongDate(_statement.End)}.";
        }

        decimal movedIn = _statement.Totals.TransferredIn;
        decimal movedOut = -_statement.Totals.TransferredOut;

        if (movedIn != 0 || movedOut != 0)
        {
            yield return $"Not counted: {Money(movedIn)} moved in and {Money(movedOut)} moved out between your own " +
                         "accounts or your household.";
        }

        if (_statement.OtherCurrencies.Count > 0)
        {
            yield return OtherCurrencies.Note(_statement.OtherCurrencies, CultureInfo.CurrentCulture);
        }
    }

    /// <summary>
    /// What was spent on each tag, as bars.
    /// </summary>
    /// <param name="container">Where it's laid out.</param>
    private void ComposeTags(IContainer container)
    {
        decimal untagged = _statement.Untagged;

        if (_statement.Tags.Count == 0 && untagged == 0)
        {
            container.EmptyNote("Nothing was spent in this period.");

            return;
        }

        decimal most = MostSpentOnOneLine(untagged);

        container.Column(column =>
        {
            column.Spacing(5);
            foreach (SpentInCategoryReport tag in _statement.Tags)
            {
                decimal spent = -tag.TotalOut;
                column.Item().Component(new BarRow(tag.Category, spent / most, Money(spent), MoneyOut));
            }

            // Last, as it isn't a tag
            if (untagged > 0)
            {
                column.Item().Component(new BarRow("Untagged", untagged / most, Money(untagged), MoneyOut));
            }
        });
    }

    /// <summary>
    /// The longest bar, the most spent on one tag or with no tag, which the others are drawn against.
    /// </summary>
    /// <param name="untagged">What was spent with no tag.</param>
    private decimal MostSpentOnOneLine(decimal untagged)
    {
        if (_statement.Tags.Count == 0)
        {
            return untagged;
        }

        return Math.Max(-_statement.Tags[0].TotalOut, untagged);
    }

    /// <summary>
    /// Each bill period due in the month and how it stands.
    /// </summary>
    /// <param name="container">Where it's laid out.</param>
    private void ComposeBills(IContainer container)
    {
        List<(Bill Bill, BillPeriod Period)> due = _statement.Bills.Bills
            .SelectMany(static x => x.Periods.Select(period => (x.Bill, period)))
            .OrderBy(static x => x.period.Due)
            .ToList();

        if (due.Count == 0)
        {
            container.EmptyNote("No bills were due in this period.");

            return;
        }

        container.Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn(3);
                columns.ConstantColumn(60);
                columns.ConstantColumn(70);
                columns.ConstantColumn(70);
                columns.ConstantColumn(60);
            });

            table.Header(header =>
            {
                header.Cell().TableHeaderCell("Bill");
                header.Cell().TableHeaderCell("Due");
                header.Cell().TableHeaderCell("Expected", alignRight: true);
                header.Cell().TableHeaderCell("Paid", alignRight: true);
                header.Cell().TableHeaderCell("Status", alignRight: true);
            });

            foreach ((Bill bill, BillPeriod period) in due)
            {
                table.Cell().TableCell().Text(bill.Name);
                table.Cell().TableCell().Text(ShortDate(period.Due));
                table.Cell().TableCell().AlignRight().Text(Money(Math.Abs(period.Expected)));
                table.Cell().TableCell().AlignRight().Text(period.Paid == 0 ? "–" : Money(Math.Abs(period.Paid)));
                table.Cell().TableCell().AlignRight().Text(BillStateText(period.State)).SemiBold()
                    .FontColor(BillStateColour(period.State));
            }
        });
    }

    /// <summary>
    /// How each budget went.
    /// </summary>
    /// <param name="container">Where it's laid out.</param>
    private void ComposeBudgets(IContainer container)
    {
        if (_statement.Budgets.Budgets.Count == 0)
        {
            container.EmptyNote("You have no budgets.");

            return;
        }

        container.Table(table =>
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

            foreach (BudgetStatus budget in _statement.Budgets.Budgets)
            {
                decimal share = budget.Available <= 0 ? 1 : budget.Spent / budget.Available;
                table.Cell().TableCell().Text(budget.Name);
                table.Cell().TableCell().AlignMiddle().Component(new ProgressBar(share, BudgetColour(budget)));
                table.Cell().TableCell().AlignRight().Text(Money(budget.Available));
                table.Cell().TableCell().AlignRight().Text(Money(budget.Spent));
                table.Cell().TableCell().AlignRight().Text(Money(budget.Remaining))
                    .FontColor(budget.Remaining < 0 ? MoneyOut : TextPrimary);
            }
        });
    }

    /// <summary>
    /// The one-off budgets running in the period.
    /// </summary>
    /// <param name="container">Where it's laid out.</param>
    private void ComposeOneOffBudgets(IContainer container)
    {
        List<OneOffBudgetsTableRow> rows =
        [
            .. _statement.OneOffBudgets.Select(static x =>
                new OneOffBudgetsTableRow(x.Name, x.StartsOn, x.EndsOn, x.Total, x.Spent, x.Remaining))
        ];

        container.Component(new OneOffBudgetsTable(rows));
    }

    /// <summary>
    /// The savings goals and debts, side by side.
    /// </summary>
    /// <param name="container">Where it's laid out.</param>
    private void ComposeGoalsAndDebts(IContainer container)
    {
        container.Row(row =>
        {
            row.Spacing(20);

            if (_statement.SavingsGoals.Count > 0)
            {
                row.RelativeItem().Column(goals =>
                {
                    goals.Spacing(8);
                    foreach (SavingsGoal goal in _statement.SavingsGoals)
                    {
                        goals.Item().Component(new LabelledProgress(goal.Name, GoalText(goal), GoalShare(goal),
                            Primary));
                    }
                });
            }

            if (_statement.Debts.Count > 0)
            {
                row.RelativeItem().Column(debts =>
                {
                    debts.Spacing(8);
                    foreach (Debt debt in _statement.Debts)
                    {
                        string detail = $"{Money(debt.Owed)} owed, {debt.PaidOffPercent:0}% paid off";
                        debts.Item().Component(new LabelledProgress(debt.Name, detail, debt.PaidOffPercent / 100,
                            Info));
                    }
                });
            }
        });
    }

    /// <summary>
    /// Every transaction in the month.
    /// </summary>
    /// <param name="container">Where it's laid out.</param>
    private void ComposeTransactions(IContainer container)
    {
        if (_statement.Transactions.Count == 0)
        {
            container.EmptyNote("No transactions in this period.");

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
                header.Cell().TableHeaderCell("Tags");
                header.Cell().TableHeaderCell("Amount", alignRight: true);
            });

            foreach (Transaction transaction in _statement.Transactions)
            {
                table.Cell().TableCell().Text(ShortDate(LocalDay(transaction)));
                table.Cell().TableCell().Column(description =>
                {
                    description.Item().Text(transaction.Description);
                    description.Item().Text(transaction.AccountName).FontSize(SmallSize).FontColor(TextSecondary);
                });
                table.Cell().TableCell().Text(TransactionNotes(transaction)).FontSize(SmallSize)
                    .FontColor(TextSecondary);
                table.Cell().TableCell().AlignRight().Text(Money(transaction.Amount, transaction.Currency))
                    .FontColor(AmountColour(transaction.Amount));
            }
        });
    }

    /// <summary>
    /// e.g. <c>£450.00 paid of £520.00 due</c>.
    /// </summary>
    private string BillsCaption()
    {
        BillMonthOverview bills = _statement.Bills;

        return $"{Money(Math.Abs(bills.Paid))} paid of {Money(Math.Abs(bills.Due))} due";
    }

    /// <summary>
    /// A bill period's state, in words.
    /// </summary>
    /// <param name="state">How it stands.</param>
    private static string BillStateText(BillState state) => state switch
    {
        BillState.Paid => "Paid",
        BillState.Late => "Late",
        BillState.Changed => "Price changed",
        _ => "Upcoming"
    };

    /// <summary>
    /// The colour a bill period's state is shown in.
    /// </summary>
    /// <param name="state">How it stands.</param>
    private static string BillStateColour(BillState state) => state switch
    {
        BillState.Paid => MoneyIn,
        BillState.Late => MoneyOut,
        BillState.Changed => Warning,
        _ => TextSecondary
    };

    /// <summary>
    /// Red when overspent.
    /// </summary>
    /// <param name="budget">How the budget went.</param>
    private static string BudgetColour(BudgetStatus budget)
    {
        if (budget.Remaining < 0)
        {
            return MoneyOut;
        }

        if (!budget.OnPace)
        {
            return Warning;
        }

        return Primary;
    }

    /// <summary>
    /// What a goal has saved, of its target when it has one.
    /// </summary>
    /// <param name="goal">The goal.</param>
    private static string GoalText(SavingsGoal goal)
    {
        if (goal.Target <= 0)
        {
            return $"{Money(goal.Saved)} saved";
        }

        return $"{Money(goal.Saved)} of {Money(goal.Target)}";
    }

    /// <param name="goal">The goal.</param>
    /// <returns>Null for a goal with no target, as there's nothing to fill.</returns>
    private static decimal? GoalShare(SavingsGoal goal)
    {
        if (goal.Target <= 0)
        {
            return null;
        }

        return goal.Saved / goal.Target;
    }

    /// <summary>
    /// Its tags, then whether it's a transfer or pending, e.g. <c>Groceries, Household · Pending</c>.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    private static string TransactionNotes(Transaction transaction)
    {
        List<string> notes = [];
        string tags = string.Join(", ", transaction.Tags);

        if (tags.Length > 0)
        {
            notes.Add(tags);
        }

        if (transaction.Transfer is { State: TransferState.Transfer })
        {
            notes.Add("Transfer");
        }

        if (transaction.Pending)
        {
            notes.Add("Pending");
        }

        return string.Join(" · ", notes);
    }

    /// <summary>
    /// Money in green and money out red, as the transactions page and the other PDFs show amounts. Transfers too, the
    /// notes column says they're a transfer.
    /// </summary>
    /// <param name="amount">The amount.</param>
    private static string AmountColour(decimal amount)
    {
        if (amount > 0)
        {
            return MoneyIn;
        }

        if (amount < 0)
        {
            return MoneyOut;
        }

        return TextPrimary;
    }

    /// <summary>
    /// The day a transaction happened, where the user is.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    private DateOnly LocalDay(Transaction transaction)
    {
        DateTime utc = DateTime.SpecifyKind(transaction.TransactionTime, DateTimeKind.Utc);

        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utc, _timeZone));
    }
}
