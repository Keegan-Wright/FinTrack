using FinanceTracker.Contracts.Reports;
using FinanceTracker.Contracts.Reports.Compare;
using FinanceTracker.Infrastructure.Exports.Pdf;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;
using static FinanceTracker.Infrastructure.Exports.Pdf.PdfFormat;
using static FinanceTracker.Infrastructure.Exports.Pdf.PdfTheme;

namespace FinanceTracker.Infrastructure.Exports.Reports;

/// <summary>
/// The compare report. Spending by category in two months side by side, all the spending first, then the biggest
/// change first.
/// </summary>
/// <param name="comparison">The two months.</param>
internal sealed class ComparisonReportSection(CategoryComparison comparison) : IComponent
{
    private const float AmountWidth = 75;

    /// <inheritdoc/>
    public void Compose(IContainer container)
    {
        if (comparison.Against is not { } against)
        {
            container.Component(new PdfSection(ReportWords.MonthName(comparison.Month), caption: null,
                x => x.EmptyNote("Your dates only cover one month. Choose dates that cover two or more to compare " +
                                 "them.")));

            return;
        }

        string title = $"{ReportWords.MonthName(comparison.Month)} against {ReportWords.MonthName(against)}";

        container.Component(new PdfSection(title, "Spending by category, in two months of your dates",
            x => ComposeTable(x, against)));
    }

    /// <summary>
    /// All the spending, then each category, in both months and how they differ.
    /// </summary>
    /// <param name="container">Where it's laid out.</param>
    /// <param name="against">The month it's set against.</param>
    private void ComposeTable(IContainer container, ReportPeriod against)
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
                header.Cell().TableHeaderCell("Change");
                header.Cell().TableHeaderCell(ShortMonth(comparison.Month), alignRight: true);
                header.Cell().TableHeaderCell(ShortMonth(against), alignRight: true);
            });

            Row(table, comparison.Total, isTotal: true);
            foreach (CategoryComparisonRow row in comparison.Categories)
            {
                Row(table, row, isTotal: false);
            }
        });
    }

    /// <summary>
    /// A category's row, all the spending in bold.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <param name="row">The category in both months.</param>
    /// <param name="isTotal">Whether it's all the spending.</param>
    private static void Row(TableDescriptor table, CategoryComparisonRow row, bool isTotal)
    {
        TextSpanDescriptor name = table.Cell().TableCell().Text(row.Category);
        TextSpanDescriptor change = table.Cell().TableCell().Text(ReportWords.Change(row)).FontColor(ChangeColour(row));
        TextSpanDescriptor spent = table.Cell().TableCell().AlignRight().Text(Money(row.Spent));

        TextSpanDescriptor againstMonth = table.Cell().TableCell().AlignRight().Text(Money(row.AgainstSpent))
            .FontColor(TextSecondary);

        if (isTotal)
        {
            name.SemiBold();
            change.SemiBold();
            spent.SemiBold();
            againstMonth.SemiBold();
        }
    }

    /// <summary>
    /// e.g. <c>Dec 26</c>.
    /// </summary>
    /// <param name="period">The month.</param>
    private static string ShortMonth(ReportPeriod period) =>
        ReportWords.ShortMonthName(period.Year, period.MonthNumber);

    /// <summary>
    /// More spent in the money out colour, less in the money in colour.
    /// </summary>
    /// <param name="row">The category in both months.</param>
    private static string ChangeColour(CategoryComparisonRow row)
    {
        if (row.Change > 0)
        {
            return MoneyOut;
        }

        if (row.Change < 0)
        {
            return MoneyIn;
        }

        return TextSecondary;
    }
}
