using FinanceTracker.Contracts.Reports.Calendar;
using FinanceTracker.Infrastructure.Exports.Pdf;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;
using static FinanceTracker.Infrastructure.Exports.Pdf.PdfFormat;
using static FinanceTracker.Infrastructure.Exports.Pdf.PdfTheme;

namespace FinanceTracker.Infrastructure.Exports.Reports;

/// <summary>
/// The calendar report. Each day shaded by what was spent, darker for more, with a key and the paydays marked,
/// newest month first, three to a row.
/// </summary>
/// <param name="calendar">Spending by day.</param>
internal sealed class SpendingCalendarReportSection(SpendingCalendar calendar) : IComponent
{
    /// <summary>
    /// How many months sit side by side.
    /// </summary>
    private const int MonthsInARow = 3;

    /// <summary>
    /// How strong the money out colour is at each level, as the page mixes it.
    /// </summary>
    private static readonly double[] Strengths = [0, 0.22, 0.45, 0.70, 1];

    /// <inheritdoc/>
    public void Compose(IContainer container)
    {
        HeatmapScale scale = new(calendar.Days.Select(static x => x.Spent));

        container.Component(new PdfSection("Spending by day", "Darker days are the ones you spent more on",
            x => ComposeCalendar(x, scale)));
    }

    /// <summary>
    /// The shade a day at <paramref name="level"/> has.
    /// </summary>
    /// <param name="level">From 0 for nothing spent to <see cref="HeatmapScale.Levels"/>.</param>
    public static string Shade(int level)
    {
        if (level == 0)
        {
            return TableLines;
        }

        return Tint(MoneyOut, Strengths[level]);
    }

    /// <summary>
    /// The countdown to payday, the key, then the months.
    /// </summary>
    /// <param name="container">Where it's laid out.</param>
    /// <param name="scale">How dark each day is.</param>
    private void ComposeCalendar(IContainer container, HeatmapScale scale)
    {
        Dictionary<DateOnly, SpendingDay> byDay = calendar.Days.ToDictionary(static x => x.Date);
        HashSet<DateOnly> paydays = [.. calendar.Paydays];
        List<DateOnly> months = Months();

        container.Column(column =>
        {
            column.Spacing(12);

            if (ReportWords.Countdown(calendar) is { } countdown)
            {
                column.Item().Text(countdown).FontColor(Primary);
            }

            column.Item().Element(x => ComposeKey(x, scale, paydays.Count > 0));

            foreach (DateOnly[] row in months.Chunk(MonthsInARow))
            {
                column.Item().ShowEntire().Row(monthRow =>
                {
                    monthRow.Spacing(16);
                    foreach (DateOnly month in row)
                    {
                        monthRow.RelativeItem().Component(new SpendingCalendarMonth(month, calendar, byDay, paydays,
                            scale));
                    }

                    for (int empty = row.Length; empty < MonthsInARow; empty++)
                    {
                        monthRow.RelativeItem();
                    }
                });
            }
        });
    }

    /// <summary>
    /// Less to more, what each shade goes up to, and the payday mark.
    /// </summary>
    /// <param name="container">Where it's laid out.</param>
    /// <param name="scale">How dark each day is.</param>
    /// <param name="hasPaydays">Whether any paydays are marked.</param>
    private static void ComposeKey(IContainer container, HeatmapScale scale, bool hasPaydays)
    {
        container.Row(key =>
        {
            key.Spacing(6);
            key.AutoItem().Text("Less").FontSize(SmallSize).FontColor(TextSecondary);
            key.AutoItem().AlignMiddle().Width(10).Height(10).Background(Shade(0)).CornerRadius(2);
            for (int level = 1; level <= HeatmapScale.Levels; level++)
            {
                int shown = level;
                key.AutoItem().Row(swatch =>
                {
                    swatch.Spacing(3);
                    swatch.AutoItem().AlignMiddle().Width(10).Height(10).Background(Shade(shown)).CornerRadius(2);
                    swatch.AutoItem().Text($"to {Money(scale.Tops[shown - 1])}").FontSize(SmallSize)
                        .FontColor(TextSecondary);
                });
            }

            key.AutoItem().Text("More").FontSize(SmallSize).FontColor(TextSecondary);

            if (hasPaydays)
            {
                key.AutoItem().PaddingLeft(10).AlignMiddle().Width(10).Height(10).Border(1.5f).BorderColor(Primary)
                    .CornerRadius(2);
                key.AutoItem().Text("Payday").FontSize(SmallSize).FontColor(TextSecondary);
            }
        });
    }

    /// <summary>
    /// The first day of each month the calendar covers, newest first.
    /// </summary>
    private List<DateOnly> Months()
    {
        List<DateOnly> months = [];
        DateOnly month = new(calendar.To.Year, calendar.To.Month, 1);
        DateOnly first = new(calendar.From.Year, calendar.From.Month, 1);

        while (month >= first)
        {
            months.Add(month);
            month = month.AddMonths(-1);
        }

        return months;
    }
}
