using FinanceTracker.Contracts.Sharing;
using FinanceTracker.Domain.Calendar;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Sharing;

public class SharingActivityLogTests : InfrastructureTestBase
{
    private const string Owner = "owner";
    private const string Actor = "actor";

    [Before(Test)]
    public async Task SetUpUsersAsync() =>
        await Scenario.Do(s => s.UserScenario.WithUser("Pat", "Owner", "pat@example.com", Owner))
            .Do(s => s.UserScenario.WithUser("Sam", "Actor", "sam@example.com", Actor));

    [Test]
    public async Task Get_SomeoneElseChangedOneOfTheirs_SaysWhoAndWhat()
    {
        // Arrange
        await RecordAsync(context => AddEvent(context, "Dentist"));

        // Act
        SharingActivityLine line = await Subject().GetActivityAsync(CancellationToken).SingleAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(line.Who).IsEqualTo("Sam Actor");
            await Assert.That(line.What).IsEqualTo("changed the Dentist calendar event");
            await Assert.That(line.On).IsEqualTo(Today);
        }
    }

    [Test]
    public async Task Get_SeveralOnOneDay_IsOneLine()
    {
        // Arrange
        await RecordAsync(context =>
        {
            AddEvent(context, "Dentist");
            AddEvent(context, "Optician");
        });

        // Act
        SharingActivityLine line = await Subject().GetActivityAsync(CancellationToken).SingleAsync(CancellationToken);

        // Assert
        await Assert.That(line.What).IsEqualTo("changed 2 of your calendar events");
    }

    [Test]
    public async Task Record_TheirOwn_IsNotKept()
    {
        // Arrange
        await using (FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken))
        {
            CalendarEvent dentist = new(OwnerId, "Dentist", Today, EventRecurrence.None);
            context.CalendarEvents.Add(dentist);
            context.RecordSharedChange(OwnerId, dentist, SharedThing.CalendarEvent, SharedChange.Changed);
            await context.SaveChangesAsync(CancellationToken);
        }

        // Act
        List<SharingActivityLine> lines =
            await Subject().GetActivityAsync(CancellationToken).ToListAsync(CancellationToken);

        // Assert
        await Assert.That(lines).IsEmpty();
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    private Guid OwnerId => Scenario.UserMappings[Owner];

    private SharingActivityLog Subject() =>
        new(CurrentUserFor(Owner), DbContextFactory, NullLogger<SharingActivityLog>.Instance,
            new FixedTimeProvider(DateTime.UtcNow, TimeZoneInfo.Utc));

    private void AddEvent(FinanceTrackerContext context, string title)
    {
        CalendarEvent calendarEvent = new(OwnerId, title, Today, EventRecurrence.None);
        context.CalendarEvents.Add(calendarEvent);

        context.RecordSharedChange(Scenario.UserMappings[Actor], calendarEvent, SharedThing.CalendarEvent,
            SharedChange.Changed);
    }

    private async Task RecordAsync(Action<FinanceTrackerContext> change)
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        change(context);
        await context.SaveChangesAsync(CancellationToken);
    }
}
