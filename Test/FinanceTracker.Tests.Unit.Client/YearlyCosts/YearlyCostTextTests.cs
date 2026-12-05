using FinanceTracker.Client.Components.YearlyCosts;
using FinanceTracker.Contracts.YearlyCosts;

namespace FinanceTracker.Tests.Unit.Client.YearlyCosts;

public class YearlyCostTextTests
{
    private static readonly DateOnly Today = new(2026, 12, 5);

    [Test]
    public async Task Covers_SaysTheTotalAndHowMany()
    {
        // Arrange
        using CultureScope culture = new();
        Contracts.YearlyCosts.YearlyCosts costs = new()
        {
            SetAsidePerMonth = 58m, Costs = [Cost(), Cost(), Cost()]
        };

        // Act & Assert
        await Assert.That(YearlyCostText.Covers(costs)).IsEqualTo("£58.00 a month covers these 3 by their dates");
    }

    [Test]
    public async Task Due_SaysWhenAndHowOften()
    {
        // Arrange
        using CultureScope culture = new();

        // Act & Assert
        using (Assert.Multiple())
        {
            await Assert.That(YearlyCostText.Due(Cost(timesAYear: 4), Today)).IsEqualTo("Due 15 Jan 2027 · Quarterly");
            await Assert.That(YearlyCostText.Due(Cost(), Today)).IsEqualTo("Due 15 Jan 2027 · Yearly");
        }
    }

    [Test]
    public async Task SetAside_NothingLeftToSave_SaysCovered()
    {
        // Arrange
        using CultureScope culture = new();

        // Act & Assert
        using (Assert.Multiple())
        {
            await Assert.That(YearlyCostText.SetAside(Cost(setAside: 53.34m))).IsEqualTo("£53.34 a month");
            await Assert.That(YearlyCostText.SetAside(Cost(setAside: 0))).IsEqualTo("Covered");
        }
    }

    [Test]
    public async Task Goal_SaysWhereAndHowMuch()
    {
        // Arrange
        using CultureScope culture = new();
        YearlyCost saving = new()
        {
            Name = "Car insurance", SavingsGoalId = Guid.NewGuid(), SavingsGoalName = "Car insurance", Saved = 120m
        };

        // Act & Assert
        using (Assert.Multiple())
        {
            await Assert.That(YearlyCostText.Goal(saving)).IsEqualTo("Saving in Car insurance, £120.00 so far");
            await Assert.That(YearlyCostText.Goal(Cost())).IsEqualTo("No savings goal");
        }
    }

    private static YearlyCost Cost(int timesAYear = 1, decimal setAside = 10m) => new()
    {
        Name = "Water", Amount = 120m, NextOn = new DateOnly(2027, 1, 15), TimesAYear = timesAYear,
        SetAsidePerMonth = setAside
    };
}
