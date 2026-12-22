using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Domain.OpenBanking.Transactions;
using static FinanceTracker.Tests.Unit.Domain.Budgeting.OneOffBudgetFixtures;

namespace FinanceTracker.Tests.Unit.Domain.Budgeting;

[Category("Domain")]
public class BudgetCalculatorOneOffTests
{
    [Test]
    public async Task ForOneOff_CountsOnlyItsDays_BothEndsIncluded()
    {
        // Arrange
        BankTransaction[] transactions =
        [
            Tagged(-40m, StartsOn.AddDays(-1), Holiday.Id),
            Tagged(-100m, StartsOn, Holiday.Id),
            Tagged(-60m, EndsOn, Holiday.Id),
            Tagged(-25m, EndsOn.AddDays(1), Holiday.Id)
        ];

        // Act
        OneOffBudgetResult result = BudgetCalculator.ForOneOff(Trip(), transactions, TimeZoneInfo.Utc, EndsOn);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result.Spent).IsEqualTo(160m);
            await Assert.That(result.Remaining).IsEqualTo(1340m);
            await Assert.That(result.PaidBefore).IsEqualTo(0m);
        }
    }

    [Test]
    public async Task ForOneOff_CountingFromEarlier_SpendingBeforeItStartsIsPaidBefore()
    {
        // Arrange, flights booked in February
        Budget trip = Trip(countsFrom: new DateOnly(2026, 2, 1));

        BankTransaction[] transactions =
        [
            Tagged(-400m, new DateOnly(2026, 2, 10), Holiday.Id),
            Tagged(-100m, StartsOn.AddDays(2), Holiday.Id)
        ];

        // Act
        OneOffBudgetResult result = BudgetCalculator.ForOneOff(trip, transactions, TimeZoneInfo.Utc,
            StartsOn.AddDays(2));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result.Spent).IsEqualTo(500m);
            await Assert.That(result.PaidBefore).IsEqualTo(400m);
            await Assert.That(result.SpentDuring).IsEqualTo(100m);
        }
    }

    [Test]
    public async Task ForOneOff_RefundsAndPending_CountAsMonthlyBudgetsDo()
    {
        // Arrange
        BankTransaction[] transactions =
        [
            Tagged(-200m, StartsOn, Holiday.Id),
            Tagged(50m, StartsOn.AddDays(1), Holiday.Id),
            Pending(-30m, StartsOn.AddDays(2), Holiday.Id)
        ];

        // Act
        OneOffBudgetResult result = BudgetCalculator.ForOneOff(Trip(), transactions, TimeZoneInfo.Utc,
            StartsOn.AddDays(2));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result.Spent).IsEqualTo(180m);
            await Assert.That(result.Pending).IsEqualTo(30m);
        }
    }

    [Test]
    public async Task ForOneOff_ASplitTransaction_CountsOnlyThePartsWithItsTags()
    {
        // Arrange
        BankTransaction dinner = Split(StartsOn, (-80m, Holiday), (-20m, EatingOut));

        // Act
        OneOffBudgetResult result = BudgetCalculator.ForOneOff(Trip(), [dinner], TimeZoneInfo.Utc, StartsOn);

        // Assert
        await Assert.That(result.Spent).IsEqualTo(80m);
    }

    [Test]
    public async Task ForOneOff_BeforeDuringAndAfter_CountsItsDaysIn()
    {
        // Act
        OneOffBudgetResult before = BudgetCalculator.ForOneOff(Trip(), [], TimeZoneInfo.Utc, StartsOn.AddDays(-3));
        OneOffBudgetResult during = BudgetCalculator.ForOneOff(Trip(), [], TimeZoneInfo.Utc, StartsOn.AddDays(6));
        OneOffBudgetResult after = BudgetCalculator.ForOneOff(Trip(), [], TimeZoneInfo.Utc, EndsOn.AddDays(30));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(before.DaysIn).IsEqualTo(0);
            await Assert.That(before.IsUpcoming).IsTrue();
            await Assert.That(during.DaysIn).IsEqualTo(7);
            await Assert.That(during.Days).IsEqualTo(14);
            await Assert.That(after.HasEnded).IsTrue();
        }
    }

    [Test]
    public async Task ForOneOff_AMonthlyBudget_Throws()
    {
        // Arrange
        Budget monthly = new(UserId, "Groceries", [EatingOut.Id], [], 100m, new BudgetMonth(2026, 6),
            RolloverMode.None);

        // Act & Assert
        await Assert.That(() => BudgetCalculator.ForOneOff(monthly, [], TimeZoneInfo.Utc, StartsOn))
            .Throws<ArgumentException>();
    }

    [Test]
    public async Task Pace_IsOverItsOwnDays_OnTopOfWhatWasPaidBefore()
    {
        // Arrange, £500 booked ahead leaves £1,000 for 14 days, half way through £500 of it is on pace
        OneOffBudgetResult result = new(1500m, 1000m, 500m, 0m, 7, 14);

        // Act
        decimal expected = result.ExpectedByNow;

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(expected).IsEqualTo(1000m);
            await Assert.That(result.OnPace).IsTrue();
            await Assert.That(result.GoingOver).IsFalse();
        }
    }

    [Test]
    public async Task Pace_SpendingFastOnAShortTrip_IsGoingOver()
    {
        // Arrange, £300 of £400 two days into a four day trip
        OneOffBudgetResult result = new(400m, 300m, 0m, 0m, 2, 4);

        // Act
        bool goingOver = result.GoingOver;

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result.PaceSettlesAfterDays).IsEqualTo(1);
            await Assert.That(result.OnPaceFor).IsEqualTo(600m);
            await Assert.That(goingOver).IsTrue();
        }
    }
}
