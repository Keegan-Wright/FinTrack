using FinanceTracker.Client.Components.Dashboard;

namespace FinanceTracker.Tests.Unit.Client.Dashboard;

public class HouseholdIncomeInRangeTests
{
    private static readonly DateOnly Today = new(2026, 11, 6);

    [Test]
    public async Task For_ThisMonth_IsAMonthsIncomeWhateverItsLength()
    {
        // Act, a pay period or calendar month is a month's pay
        HouseholdIncomeInRange? income = 
            HouseholdIncomeInRange.For(3_000m, false, DashboardRangePreset.ThisMonth, Today);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(income!.Amount).IsEqualTo(3_000m);
            await Assert.That(income.Period).IsEqualTo("a month");
        }
    }

    [Test]
    public async Task For_Last30Days_IsThirtyDaysOfTheYear()
    {
        // Act, 3,650 a month is 43,800 a year, 120 a day
        HouseholdIncomeInRange? income = 
            HouseholdIncomeInRange.For(3_650m, false, DashboardRangePreset.Last30Days, Today);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(income!.Amount).IsEqualTo(3_600m);
            await Assert.That(income.Period).IsEqualTo("over 30 days");
        }
    }

    [Test]
    [Arguments(2026, 1, 1, 120)]
    [Arguments(2026, 7, 2, 21_960)]
    [Arguments(2026, 12, 31, 43_800)]
    public async Task For_ThisYear_IsTheShareOfTheYearSoFar(int year, int month, int day, int expected)
    {
        // Arrange, 3,650 a month is 43,800 a year, 120 a day
        DateOnly today = new(year, month, day);

        // Act
        HouseholdIncomeInRange? income = 
            HouseholdIncomeInRange.For(3_650m, false, DashboardRangePreset.ThisYear, today);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(income!.Amount).IsEqualTo(expected);
            await Assert.That(income.Period).IsEqualTo("so far this year");
        }
    }

    [Test]
    public async Task For_ThisYearInALeapYear_CountsItsExtraDay()
    {
        // Arrange, 3,660 a month is 43,920 a year, 120 a day in a leap year
        DateOnly lastDay = new(2028, 12, 31);

        // Act
        HouseholdIncomeInRange? income = 
            HouseholdIncomeInRange.For(3_660m, false, DashboardRangePreset.ThisYear, lastDay);

        // Assert
        await Assert.That(income!.Amount).IsEqualTo(43_920m);
    }

    [Test]
    [Arguments(0)]
    [Arguments(-1)]
    public async Task For_NoIncomeGiven_IsNothing(int monthly)
    {
        // Act
        HouseholdIncomeInRange? income = 
            HouseholdIncomeInRange.For(monthly, false, DashboardRangePreset.ThisMonth, Today);

        // Assert
        await Assert.That(income).IsNull();
    }
}
