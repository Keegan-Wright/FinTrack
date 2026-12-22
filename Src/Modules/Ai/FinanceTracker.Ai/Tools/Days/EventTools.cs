using System.ComponentModel;
using FinanceTracker.Contracts.Calendar;
using FinanceTracker.Contracts.Services;

namespace FinanceTracker.Ai.Tools.Days;

/// <summary>
/// Tools for the events on the user's calendar.
/// </summary>
/// <param name="calendarService">Reads the events, the same as the calendar page.</param>
/// <param name="pageLinks">Makes the links to the pages its results can be checked on.</param>
public sealed class EventTools(ICalendarService calendarService, PageLinks pageLinks)
{
    /// <summary>
    /// The events on the user's calendar.
    /// </summary>
    /// <param name="includePast">Whether one-offs that have passed are given too.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    [AiTool("get_events")]
    [Description("Lists the events the user put on their calendar, such as birthdays and trips, the next first, " +
        "with what they want saved for each.")]
    public async Task<EventList> GetEventsAsync(
        [Description("Whether to include one-off events that have passed. Defaults to false.")]
        bool includePast = false,
        CancellationToken cancellationToken = default)
    {
        List<EventFound> events = [];

        await foreach (CalendarEvent calendarEvent in calendarService.GetEventsAsync(cancellationToken))
        {
            if (calendarEvent.NextOn is null && !includePast)
            {
                continue;
            }

            events.Add(new EventFound(calendarEvent.Title, calendarEvent.Date, calendarEvent.NextOn,
                calendarEvent.Recurrence == EventRecurrence.Yearly, calendarEvent.SavingsTarget,
                calendarEvent.SavingsGoalName, calendarEvent.Notes, calendarEvent.SharedBy));
        }

        List<EventFound> nextFirst = events
            .OrderBy(static x => x.NextOn ?? DateOnly.MaxValue)
            .ThenByDescending(static x => x.Date)
            .ToList();

        return new EventList(nextFirst.Take(ToolText.MostRows).ToList(), nextFirst.Count > ToolText.MostRows,
            events.Count == 0 ? ToolText.NoneKept("events") : ToolText.FromPeople,
            pageLinks.For(ToolLinks.Calendar));
    }
}
