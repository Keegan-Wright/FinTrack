using FinanceTracker.Contracts.Classifications;
using FinanceTracker.Contracts.Reports.Groups;
using FinanceTracker.Infrastructure.Exports.Pdf;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;
using static FinanceTracker.Infrastructure.Exports.Pdf.PdfFormat;
using static FinanceTracker.Infrastructure.Exports.Pdf.PdfTheme;

namespace FinanceTracker.Infrastructure.Exports.Reports;

/// <summary>
/// The needs and wants report. The latest month's needs, wants and savings as shares of money in against the user's
/// split, then every month's spending by group.
/// </summary>
/// <param name="groups">Needs, wants and savings.</param>
internal sealed class NeedsAndWantsReportSection(TagGroupReport groups) : IComponent
{
    private const float AmountWidth = 65;

    /// <inheritdoc/>
    public void Compose(IContainer container)
    {
        if (!groups.HasGroupedTags)
        {
            container.Component(new PdfSection("Needs, wants and savings", caption: null, x => x.EmptyNote(
                "None of your tags are in a group yet. Put each one in needs, wants or savings under Tags, and this " +
                "shows how your money in is shared out.")));

            return;
        }

        if (groups.Months.Count == 0)
        {
            container.EmptyNote("No transactions match these filters.");

            return;
        }

        TagGroupReportMonth latest = groups.Months[^1];

        container.Column(column =>
        {
            column.Spacing(20);
            column.Item().Component(new PdfSection(TagGroupFigures.MonthName(latest),
                $"Shares of money in, against your {TagGroupFigures.SplitText(groups.Split)}",
                x => ComposeLatest(x, latest)));
            column.Item().Component(new PdfSection("Month by month", "Spending in each group", ComposeMonths));
        });
    }

    /// <summary>
    /// The latest month's money in, each group's share of it against the aim, and spending in no group.
    /// </summary>
    /// <param name="container">Where it's laid out.</param>
    /// <param name="latest">The latest month.</param>
    private void ComposeLatest(IContainer container, TagGroupReportMonth latest)
    {
        container.Column(column =>
        {
            column.Spacing(10);
            column.Item().Element(x => Line(x, "Money in", detail: null, latest.MoneyIn));

            foreach (TagGroup group in Enum.GetValues<TagGroup>())
            {
                decimal amount = TagGroupFigures.Amount(latest, group);
                int? share = TagGroupFigures.ShareOfMoneyIn(latest, amount);
                int aim = TagGroupFigures.Aim(groups.Split, group);
                column.Item().Column(item =>
                {
                    item.Item().Element(x => Line(x, Plural(group), ShareText(share, aim), amount));
                    if (share is { } percent)
                    {
                        item.Item().PaddingTop(3).Element(x => ShareBar(x, percent, aim, Colour(group)));
                    }
                });
            }

            column.Item().Element(x => Line(x, "Other spending", "No tag in a group", latest.Other));
        });
    }

    /// <summary>
    /// Every month's money in and spending in each group.
    /// </summary>
    /// <param name="container">Where it's laid out.</param>
    private void ComposeMonths(IContainer container)
    {
        container.Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn(2);
                for (int column = 0; column < 5; column++)
                {
                    columns.ConstantColumn(AmountWidth);
                }
            });

            table.Header(header =>
            {
                header.Cell().TableHeaderCell("Month");
                header.Cell().TableHeaderCell("Money in", alignRight: true);
                header.Cell().TableHeaderCell("Needs", alignRight: true);
                header.Cell().TableHeaderCell("Wants", alignRight: true);
                header.Cell().TableHeaderCell("Savings", alignRight: true);
                header.Cell().TableHeaderCell("Other", alignRight: true);
            });

            foreach (TagGroupReportMonth month in groups.Months.Reverse())
            {
                table.Cell().TableCell().Text(TagGroupFigures.MonthName(month));
                table.Cell().TableCell().AlignRight().Text(Money(month.MoneyIn));
                table.Cell().TableCell().AlignRight().Text(Money(month.Needs));
                table.Cell().TableCell().AlignRight().Text(Money(month.Wants));
                table.Cell().TableCell().AlignRight().Text(Money(month.Savings));
                table.Cell().TableCell().AlignRight().Text(Money(month.Other)).FontColor(TextSecondary);
            }
        });
    }

    /// <summary>
    /// A name, what it means, and its amount on the right.
    /// </summary>
    /// <param name="container">Where it's laid out.</param>
    /// <param name="name">e.g. <c>Needs</c>.</param>
    /// <param name="detail">e.g. its share of money in, null for none.</param>
    /// <param name="amount">Its amount.</param>
    private static void Line(IContainer container, string name, string? detail, decimal amount)
    {
        container.Row(row =>
        {
            row.RelativeItem().Column(text =>
            {
                text.Item().Text(name).SemiBold();
                if (detail is not null)
                {
                    text.Item().Text(detail).FontSize(SmallSize).FontColor(TextSecondary);
                }
            });
            row.AutoItem().AlignMiddle().Text(Money(amount));
        });
    }

    /// <summary>
    /// The group's share of money in as a bar, with its aim marked across it.
    /// </summary>
    /// <param name="container">Where it's laid out.</param>
    /// <param name="percent">Its share of money in.</param>
    /// <param name="aim">The share the user aims for.</param>
    /// <param name="colour">The group's colour.</param>
    private static void ShareBar(IContainer container, int percent, int aim, string colour)
    {
        float aimAt = Math.Clamp(aim, 0, 100) / 100f;

        container.Layers(layers =>
        {
            layers.PrimaryLayer().Component(new ProgressBar(percent / 100m, colour));
            layers.Layer().Row(row =>
            {
                if (aimAt > 0)
                {
                    row.RelativeItem(aimAt);
                }

                row.ConstantItem(2).Background(TextPrimary);
                if (aimAt < 1)
                {
                    row.RelativeItem(1 - aimAt);
                }
            });
        });
    }

    /// <summary>
    /// e.g. <c>42% of money in, aiming for 50%</c>.
    /// </summary>
    /// <param name="share">Its share of money in, null when nothing came in.</param>
    /// <param name="aim">The share the user aims for.</param>
    private static string ShareText(int? share, int aim)
    {
        if (share is not { } percent)
        {
            return $"No money in this month, aiming for {aim}%";
        }

        return $"{percent}% of money in, aiming for {aim}%";
    }

    /// <summary>
    /// The group's name as the report says it, e.g. <c>Needs</c>.
    /// </summary>
    /// <param name="group">The group.</param>
    private static string Plural(TagGroup group) => group switch
    {
        TagGroup.Need => "Needs",
        TagGroup.Want => "Wants",
        _ => "Savings"
    };

    /// <summary>
    /// The group's colour, as the page has it.
    /// </summary>
    /// <param name="group">The group.</param>
    private static string Colour(TagGroup group) => group switch
    {
        TagGroup.Need => Need,
        TagGroup.Want => Want,
        _ => Savings
    };
}
