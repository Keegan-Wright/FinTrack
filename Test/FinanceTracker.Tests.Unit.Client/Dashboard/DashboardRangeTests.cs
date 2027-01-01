using FinanceTracker.Client.Components.Dashboard;
using FinanceTracker.Contracts.PayPeriods;

namespace FinanceTracker.Tests.Unit.Client.Dashboard;

public class DashboardRangeTests
{
    private static readonly PayPeriod Previous = new()
    {
        Start = new DateOnly(2026, 9, 30), End = new DateOnly(2026, 10, 29), Month = new DateOnly(2026, 10, 1)
    };

    [Test]
    public async Task ComparedWith_ThisMonth_IsTheSamePointInThePeriodBefore()
    {
        // Arrange, paid on 30 Oct and now midday on the day after
        DashboardRange range = Range(DashboardRangePreset.ThisMonth, new DateTime(2026, 10, 30),
            new DateTime(2026, 10, 31, 12, 0, 0));

        // Act
        (DateTime from, DateTime to) = range.ComparedWith();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(from).IsEqualTo(new DateTime(2026, 9, 30));
            await Assert.That(to).IsEqualTo(new DateTime(2026, 10, 1, 12, 0, 0));
        }
    }

    [Test]
    public async Task ComparedWith_LongerThanThePeriodBefore_StopsWhereThisOneStarts()
    {
        // Arrange, 31 days in when the period before had 30
        DateTime start = new(2026, 10, 30);
        DashboardRange range = Range(DashboardRangePreset.ThisMonth, start, start.AddDays(30.5));

        // Act
        (DateTime _, DateTime to) = range.ComparedWith();

        // Assert
        await Assert.That(to).IsEqualTo(start);
    }

    [Test]
    public async Task ComparedWith_AnotherRange_IsAsManyDaysBeforeIt()
    {
        // Arrange
        DateTime start = new(2026, 10, 2, 12, 0, 0);
        DashboardRange range = Range(DashboardRangePreset.Last30Days, start, start.AddDays(30));

        // Act
        (DateTime from, DateTime to) = range.ComparedWith();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(from).IsEqualTo(start.AddDays(-31));
            await Assert.That(to).IsEqualTo(start);
        }
    }

    private static DashboardRange Range(DashboardRangePreset preset, DateTime from, DateTime to) =>
        new(preset, FollowsPay: true, from, to, Previous, new DateOnly(2026, 11, 1));
}
