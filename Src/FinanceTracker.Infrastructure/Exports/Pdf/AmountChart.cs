using QuestPDF.Fluent;
using QuestPDF.Infrastructure;
using static FinanceTracker.Infrastructure.Exports.Pdf.PdfTheme;

namespace FinanceTracker.Infrastructure.Exports.Pdf;

/// <summary>
/// A bar for each amount, e.g. what was spent each month, with the average marked across each bar when there is one.
/// The labels thin out so a dozen at most show.
/// </summary>
/// <param name="bars">The bars, left to right.</param>
/// <param name="colour">The bars' colour.</param>
/// <param name="barName">What the bars are, for the key, e.g. <c>Spent</c>.</param>
internal sealed class AmountChart(IReadOnlyList<AmountChartBar> bars, string colour, string barName) : IComponent
{
    private const float PlotHeight = 80;
    private const int MostLabels = 12;

    /// <inheritdoc/>
    public void Compose(IContainer container)
    {
        decimal biggest = bars.Select(static x => Math.Max(x.Amount, x.Average ?? 0)).DefaultIfEmpty(0).Max();
        bool hasAverage = bars.Any(static x => x.Average is not null);
        int labelEvery = Math.Max(1, (int)Math.Ceiling(bars.Count / (double)MostLabels));

        container.Column(column =>
        {
            column.Item().Row(legend =>
            {
                legend.Spacing(12);
                legend.RelativeItem().Text($"Up to {PdfFormat.Money(biggest)}").FontSize(SmallSize)
                    .FontColor(TextSecondary);
                legend.AutoItem().Element(item => Key(item, colour, barName, height: 8));
                if (hasAverage)
                {
                    legend.AutoItem().Element(item => Key(item, TextPrimary, "Average", height: 2));
                }
            });

            column.Item().PaddingTop(6).BorderBottom(1).BorderColor(Divider).Height(PlotHeight).Row(plot =>
            {
                plot.Spacing(3);
                foreach (AmountChartBar bar in bars)
                {
                    plot.RelativeItem().Layers(layers =>
                    {
                        layers.PrimaryLayer().AlignBottom().Element(x => Bar(x, bar.Amount, biggest));
                        if (bar.Average is { } average && biggest > 0)
                        {
                            float height = (float)(average / biggest) * PlotHeight;
                            layers.Layer().AlignBottom().PaddingBottom(Math.Max(0, height - 1))
                                .Height(2).Background(TextPrimary);
                        }
                    });
                }
            });

            column.Item().PaddingTop(3).Row(labels =>
            {
                labels.Spacing(3);
                for (int index = 0; index < bars.Count; index++)
                {
                    string label = index % labelEvery == 0 ? bars[index].Label : string.Empty;
                    labels.RelativeItem().AlignCenter().Text(label).FontSize(SmallSize).FontColor(TextSecondary);
                }
            });
        });
    }

    /// <summary>
    /// A bar as tall as <paramref name="amount"/> is of <paramref name="biggest"/>.
    /// </summary>
    /// <param name="container">Where it's drawn.</param>
    /// <param name="amount">Its amount.</param>
    /// <param name="biggest">The tallest any bar or average reaches.</param>
    private void Bar(IContainer container, decimal amount, decimal biggest)
    {
        if (amount <= 0 || biggest <= 0)
        {
            return;
        }

        float height = Math.Max(1, (float)(amount / biggest) * PlotHeight);
        container.Height(height).Background(colour).CornerRadius(2);
    }

    /// <summary>
    /// A swatch and its name in the key.
    /// </summary>
    /// <param name="container">Where it's drawn.</param>
    /// <param name="swatch">The swatch's colour.</param>
    /// <param name="text">What it stands for.</param>
    /// <param name="height">The swatch's height, a block for bars or a line for the average.</param>
    private static void Key(IContainer container, string swatch, string text, float height)
    {
        container.Row(key =>
        {
            key.Spacing(4);
            key.AutoItem().AlignMiddle().Width(8).Height(height).Background(swatch);
            key.AutoItem().Text(text).FontSize(SmallSize).FontColor(TextSecondary);
        });
    }
}
