using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.Calendar;
using FinanceTracker.Domain.SavingsGoals;
using FinanceTracker.Domain.YearlyCosts;

namespace FinanceTracker.Tests.Unit.Domain.YearlyCosts;

[Category("Domain")]
public class YearlyCostCalculatorTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly Guid AccountId = Guid.NewGuid();
    private static readonly DateOnly Today = new(2026, 12, 5);

    [Test]
    [Arguments(2026, 12, 20, 1)]
    [Arguments(2027, 1, 4, 1)]
    [Arguments(2027, 1, 5, 1)]
    [Arguments(2027, 3, 21, 3)]
    [Arguments(2027, 12, 5, 12)]
    public async Task MonthsLeft_CountsWholeMonthsAtLeastOne(int year, int month, int day, int expected) =>
        await Assert.That(YearlyCostCalculator.MonthsLeft(Today, new DateOnly(year, month, day))).IsEqualTo(expected);

    [Test]
    public async Task SetAside_WhatsStillNeededOverTheMonthsLeft()
    {
        // Act, 640 in 3 months with 160 saved
        decimal setAside = YearlyCostCalculator.SetAside(640m, 160m, Today, new DateOnly(2027, 3, 21));

        // Assert
        await Assert.That(setAside).IsEqualTo(160m);
    }

    [Test]
    public async Task SetAside_AlreadySaved_IsNothing() =>
        await Assert.That(YearlyCostCalculator.SetAside(640m, 700m, Today, new DateOnly(2027, 3, 21)))
            .IsEqualTo(0m);

    [Test]
    public async Task From_QuarterlyAndYearlyBillsAndYearlyEventsWithAnAmount_SoonestFirst()
    {
        // Arrange
        Bill insurance = NewBill("Car insurance", BillFrequency.Yearly, new DateOnly(2026, 3, 21), 640m);
        Bill water = NewBill("Water", BillFrequency.Quarterly, new DateOnly(2026, 1, 15), 120m);
        Bill streaming = NewBill("Streaming", BillFrequency.Monthly, new DateOnly(2026, 1, 1), 10.99m);
        Bill ended = NewBill("Old insurance", BillFrequency.Yearly, new DateOnly(2025, 6, 1), 500m);
        ended.End(new DateOnly(2026, 6, 2));
        CalendarEvent licence = new(UserId, "TV licence", new DateOnly(2026, 2, 1), EventRecurrence.Yearly);
        licence.SetSavingsTarget(174.50m);
        CalendarEvent birthday = new(UserId, "Birthday", new DateOnly(2026, 5, 1), EventRecurrence.Yearly);

        // Act
        IReadOnlyList<YearlyCost> costs = YearlyCostCalculator.From([insurance, water, streaming, ended],
            [licence, birthday], new Dictionary<Guid, decimal>(), Today);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(costs.Select(static x => x.Name))
                .IsEquivalentTo(["Water", "TV licence", "Car insurance"],
                    TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That(costs[0].NextOn).IsEqualTo(new DateOnly(2027, 1, 15));
            await Assert.That(costs[0].TimesAYear).IsEqualTo(4);
            await Assert.That(costs[1].Source).IsEqualTo(YearlyCostSource.Event);
            await Assert.That(costs[2].SetAsidePerMonth).IsEqualTo(213.33m);
        }
    }

    [Test]
    public async Task From_WithAGoal_TakesWhatItHasSavedOff()
    {
        // Arrange
        Bill insurance = NewBill("Car insurance", BillFrequency.Yearly, new DateOnly(2026, 3, 21), 640m);
        SavingsGoal goal = new(UserId, "Car insurance", 340m, 0, 0, null);
        insurance.LinkSavingsGoal(goal, Today);

        // Act
        YearlyCost cost = YearlyCostCalculator.From([insurance], [],
            new Dictionary<Guid, decimal> { [goal.Id] = goal.Saved }, Today).Single();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cost.Saved).IsEqualTo(340m);
            await Assert.That(cost.SetAsidePerMonth).IsEqualTo(100m);
        }
    }

    private static Bill NewBill(string name, BillFrequency frequency, DateOnly startsOn, decimal amount) =>
        new(UserId, AccountId, name, name, frequency, amount, startsOn, BillSource.Manual);
}
