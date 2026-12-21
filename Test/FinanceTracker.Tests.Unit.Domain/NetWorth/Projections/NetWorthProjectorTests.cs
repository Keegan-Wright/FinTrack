using FinanceTracker.Domain.Assets;
using FinanceTracker.Domain.NetWorth.Projections;

namespace FinanceTracker.Tests.Unit.Domain.NetWorth.Projections;

[Category("Domain")]
public class NetWorthProjectorTests
{
    private static readonly DateOnly ThisMonth = new(2026, 12, 1);
    private static readonly DateOnly BornIn = new(1990, 6, 1);
    private static readonly ProjectionAssumptions AtInflation =
        new(2, ProjectionGrowthRates.FollowingInflation, AddFreedPayments: true);

    [Test]
    public async Task Project_EverythingAtInflation_AddsWhatsSavedInTodaysMoney()
    {
        // Arrange
        ProjectionInputs inputs = new(1_000m, [], [], 100m);

        // Act
        ProjectionOutcome outcome = NetWorthProjector.Project(inputs, AtInflation, ThisMonth, BornIn, 12);

        // Assert
        await Assert.That(outcome.Years[^1].Middle).IsBetween(2_199.99m, 2_200.01m);
    }

    [Test]
    public async Task Project_AGrowthAboveInflation_GrowsByTheDifference()
    {
        // Arrange
        ProjectionInputs inputs = new(0, [new ProjectedAsset(AssetKind.Pension, 10_000m, 0, false)], [], 0);

        ProjectionAssumptions assumptions = AtInflation with
        {
            GrowthRates = ProjectionGrowthRates.FollowingInflation with { Pension = 5 }
        };

        // Act
        ProjectionOutcome outcome = NetWorthProjector.Project(inputs, assumptions, ThisMonth, BornIn, 12);

        // Assert, 5% a year less 2% inflation
        await Assert.That(outcome.Years[^1].Middle).IsBetween(10_294.11m, 10_294.13m);
    }

    [Test]
    public async Task Project_WhatsAddedEachMonth_AddsToTheAsset()
    {
        // Arrange
        ProjectionInputs inputs = new(0, [new ProjectedAsset(AssetKind.Pension, 0, 250m, false)], [], 0);

        // Act
        ProjectionOutcome outcome = NetWorthProjector.Project(inputs, AtInflation, ThisMonth, BornIn, 12);

        // Assert
        await Assert.That(outcome.Years[^1].Middle).IsBetween(2_999.99m, 3_000.01m);
    }

    [Test]
    public async Task Project_Band_RunsLowerAndHigherThanTheMiddle()
    {
        // Arrange
        ProjectionInputs inputs = new(0, [new ProjectedAsset(AssetKind.Investments, 10_000m, 0, false)], [], 0);

        // Act
        ProjectionOutcome outcome = NetWorthProjector.Project(inputs, AtInflation, ThisMonth, BornIn, 120);

        // Assert
        ProjectionYear end = outcome.Years[^1];

        using (Assert.Multiple())
        {
            await Assert.That(end.Low).IsLessThan(end.Middle);
            await Assert.That(end.High).IsGreaterThan(end.Middle);
        }
    }

    [Test]
    public async Task Project_ADebtPaidOff_SaysWhenAndAddsItsPaymentToSaving()
    {
        // Arrange
        ProjectionAssumptions flat = new(0, ProjectionGrowthRates.FollowingInflation, AddFreedPayments: true);
        ProjectionInputs inputs = new(0, [], [new ProjectedDebt("Car loan", 1_200m, 0, 100m, false)], 0);

        // Act
        ProjectionOutcome outcome = NetWorthProjector.Project(inputs, flat, ThisMonth, BornIn, 24);

        // Assert, paid off after a year, its 100 a month kept for the year after
        using (Assert.Multiple())
        {
            await Assert.That(outcome.Payoffs).HasSingleItem();
            await Assert.That(outcome.Payoffs[0].On).IsEqualTo(ThisMonth.AddMonths(12));
            await Assert.That(outcome.Years[0].Middle).IsEqualTo(-1_200m);
            await Assert.That(outcome.Years[^1].Middle).IsEqualTo(1_200m);
        }
    }

    [Test]
    public async Task Project_FreedPaymentsOff_KeepsSavingAsItWas()
    {
        // Arrange
        ProjectionAssumptions flat = new(0, ProjectionGrowthRates.FollowingInflation, AddFreedPayments: false);
        ProjectionInputs inputs = new(0, [], [new ProjectedDebt("Car loan", 1_200m, 0, 100m, false)], 0);

        // Act
        ProjectionOutcome outcome = NetWorthProjector.Project(inputs, flat, ThisMonth, BornIn, 24);

        // Assert
        await Assert.That(outcome.Years[^1].Middle).IsEqualTo(0m);
    }

    [Test]
    public async Task Project_ADebtWithNoPayment_StaysLevel()
    {
        // Arrange
        ProjectionAssumptions flat = new(0, ProjectionGrowthRates.FollowingInflation, AddFreedPayments: true);
        ProjectionInputs inputs = new(0, [], [new ProjectedDebt("Family loan", 500m, 10, 0, false)], 0);

        // Act
        ProjectionOutcome outcome = NetWorthProjector.Project(inputs, flat, ThisMonth, BornIn, 24);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(outcome.Years[^1].Middle).IsEqualTo(-500m);
            await Assert.That(outcome.Payoffs).IsEmpty();
        }
    }

    [Test]
    public async Task Project_AHome_LeavesItAndItsMortgageOutOfTheFigureWithout()
    {
        // Arrange
        ProjectionInputs inputs = new(5_000m, [new ProjectedAsset(AssetKind.Property, 200_000m, 0, true)],
            [new ProjectedDebt("Mortgage", 150_000m, 4, 800m, true)], 0);

        // Act
        ProjectionOutcome outcome = NetWorthProjector.Project(inputs, AtInflation, ThisMonth, BornIn, 12);

        // Assert
        ProjectionYear today = outcome.Years[0];

        using (Assert.Multiple())
        {
            await Assert.That(today.Middle).IsEqualTo(55_000m);
            await Assert.That(today.WithoutHome).IsEqualTo(5_000m);
        }
    }

    [Test]
    public async Task Project_PartYear_GivesTodayEachYearAndTheEnd()
    {
        // Arrange
        ProjectionInputs inputs = new(0, [], [], 0);

        // Act
        ProjectionOutcome outcome = NetWorthProjector.Project(inputs, AtInflation, ThisMonth, BornIn, 30);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(outcome.Years.Select(static x => x.On)).IsEquivalentTo(
                [ThisMonth, ThisMonth.AddMonths(12), ThisMonth.AddMonths(24), ThisMonth.AddMonths(30)]);

            await Assert.That(outcome.Years.Select(static x => x.Age)).IsEquivalentTo([36, 37, 38, 39]);
        }
    }

    [Test]
    [Arguments(5, 36)]
    [Arguments(6, 37)]
    public async Task AgeOn_ByMonth_CountsFromTheMonthBorn(int month, int expected)
    {
        // Act
        int age = NetWorthProjector.AgeOn(BornIn, new DateOnly(2027, month, 1));

        // Assert
        await Assert.That(age).IsEqualTo(expected);
    }
}
