using QuestPDF.Fluent;
using QuestPDF.Infrastructure;
using static FinanceTracker.Infrastructure.Exports.Pdf.PdfFormat;
using static FinanceTracker.Infrastructure.Exports.Pdf.PdfTheme;

namespace FinanceTracker.Infrastructure.Exports.Pdf;

/// <summary>
/// One-off budgets with their days, and what was spent of each one's total.
/// </summary>
/// <param name="rows">The budgets, in the order shown.</param>
internal sealed class OneOffBudgetsTable(IReadOnlyList<OneOffBudgetsTableRow> rows) : IComponent
{
    /// <inheritdoc/>
    public void Compose(IContainer container) => container.Table(table =>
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
            header.Cell().TableHeaderCell("Total", alignRight: true);
            header.Cell().TableHeaderCell("Spent", alignRight: true);
            header.Cell().TableHeaderCell("Left", alignRight: true);
        });

        foreach (OneOffBudgetsTableRow row in rows)
        {
            decimal share = row.Total <= 0 ? 1 : row.Spent / row.Total;
            string colour = row.Left < 0 ? MoneyOut : Primary;

            table.Cell().TableCell().Text(text =>
            {
                text.Line(row.Name);
                text.Span(DateRange(row.StartsOn, row.EndsOn)).FontColor(TextSecondary);
            });

            table.Cell().TableCell().AlignMiddle().Component(new ProgressBar(share, colour));
            table.Cell().TableCell().AlignRight().Text(Money(row.Total));
            table.Cell().TableCell().AlignRight().Text(Money(row.Spent));

            table.Cell().TableCell().AlignRight().Text(Money(row.Left))
                .FontColor(row.Left < 0 ? MoneyOut : TextPrimary);
        }
    });
}
