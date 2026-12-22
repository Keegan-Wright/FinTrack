using FinanceTracker.Contracts.Reports.Calendar;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using static FinanceTracker.Infrastructure.Exports.Pdf.PdfFormat;
using static FinanceTracker.Infrastructure.Exports.Pdf.PdfTheme;

namespace FinanceTracker.Infrastructure.Exports.Reports;

/// <summary>
/// One month of the spending calendar. Its name, the weekdays from the culture's first, then each day shaded by what
/// was spent. Days outside the calendar's dates are left pale, paydays are outlined and today is bold.
/// </summary>
/// <param name="month">The month's first day.</param>
/// <param name="calendar">Spending by day.</param>
/// <param name="byDay">What was spent each day, by day.</param>
/// <param name="paydays">The paydays.</param>
/// <param name="scale">How dark each day is.</param>
internal sealed class SpendingCalendarMonth(DateOnly month, SpendingCalendar calendar,
    IReadOnlyDictionary<DateOnly, SpendingDay> byDay, IReadOnlySet<DateOnly> paydays, HeatmapScale scale) : IComponent
{
    private const float DayHeight = 16;

    /// <inheritdoc/>
    public void Compose(IContainer container)
    {
        DayOfWeek firstDayOfWeek = Culture.DateTimeFormat.FirstDayOfWeek;
        int blanks = ((int)month.DayOfWeek - (int)firstDayOfWeek + 7) % 7;

        container.Column(column =>
        {
            column.Item().PaddingBottom(4).Text(month.ToString("MMMM yyyy", Culture)).SemiBold();
            column.Item().Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    for (int day = 0; day < 7; day++)
                    {
                        columns.RelativeColumn();
                    }
                });

                for (int day = 0; day < 7; day++)
                {
                    string name = Culture.DateTimeFormat.AbbreviatedDayNames[((int)firstDayOfWeek + day) % 7];
                    table.Cell().AlignCenter().Text(name[..Math.Min(2, name.Length)]).FontSize(SmallSize - 1)
                        .FontColor(TextSecondary);
                }

                for (int blank = 0; blank < blanks; blank++)
                {
                    table.Cell();
                }

                for (DateOnly date = month; date.Month == month.Month; date = date.AddDays(1))
                {
                    table.Cell().Padding(1).Element(x => Day(x, date));
                }
            });
        });
    }

    /// <summary>
    /// A day, shaded by what was spent.
    /// </summary>
    /// <param name="container">Where it's drawn.</param>
    /// <param name="date">The day.</param>
    private void Day(IContainer container, DateOnly date)
    {
        string number = date.Day.ToString(Culture);
        IContainer cell = container.Height(DayHeight).CornerRadius(2);

        if (date < calendar.From || date > calendar.To)
        {
            cell.AlignCenter().AlignMiddle().Text(number).FontSize(SmallSize - 1).FontColor(Divider);

            return;
        }

        int level = scale.LevelOf(byDay.GetValueOrDefault(date)?.Spent ?? 0m);
        cell = cell.Background(SpendingCalendarReportSection.Shade(level));

        if (paydays.Contains(date))
        {
            cell = cell.Border(1.5f).BorderColor(Primary);
        }

        TextBlockDescriptor text = cell.AlignCenter().AlignMiddle().Text(number).FontSize(SmallSize - 1);
        string colour = level == HeatmapScale.Levels ? Colors.White : TextPrimary;
        text.FontColor(colour);

        if (date == calendar.Today)
        {
            text.Bold().Underline();
        }
    }
}
