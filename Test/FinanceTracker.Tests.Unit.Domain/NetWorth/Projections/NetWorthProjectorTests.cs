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
    public async Task Project_Range_RunsLowerAndHigherThanTheMiddle()
    {
        // Act
        ProjectionOutcome outcome = NetWorthProjector.Project(Invested(10_000m), AtInflation, ThisMonth, BornIn, 120);

        // Assert, 8 in 10 of a 15% swing over 10 years is from about 0.57 to 1.76 times
        ProjectionYear end = outcome.Years[^1];

        using (Assert.Multiple())
        {
            await Assert.That(end.Middle).IsBetween(9_999.99m, 10_000.01m);
            await Assert.That(end.Low).IsBetween(5_300m, 6_100m);
            await Assert.That(end.High).IsBetween(16_400m, 18_900m);
        }
    }

    [Test]
    public async Task Project_NothingSwings_HasNoRange()
    {
        // Arrange
        ProjectionAssumptions steady = AtInflation with { Swings = new ProjectionSwings(0, 0, 0, 0, 0, 0) };

        // Act
        ProjectionOutcome outcome = NetWorthProjector.Project(Invested(10_000m), steady, ThisMonth, BornIn, 120);

        // Assert
        ProjectionYear end = outcome.Years[^1];

        using (Assert.Multiple())
        {
            await Assert.That(end.Low).IsEqualTo(end.Middle);
            await Assert.That(end.High).IsEqualTo(end.Middle);
        }
    }

    [Test]
    public async Task Project_Again_GivesTheSameRange()
    {
        // Act
        ProjectionOutcome first = NetWorthProjector.Project(Invested(10_000m), AtInflation, ThisMonth, BornIn, 60);
        ProjectionOutcome longer = NetWorthProjector.Project(Invested(10_000m), AtInflation, ThisMonth, BornIn, 120);

        // Assert, a later end doesn't change the years before it either
        await Assert.That(longer.Years.Take(first.Years.Count))
            .IsEquivalentTo(first.Years, TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task Project_InvestmentsAndAPension_SwingTogether()
    {
        // Arrange
        ProjectionAssumptions same = AtInflation with { Swings = new ProjectionSwings(15, 15, 15, 15, 15, 15) };

        ProjectionInputs both = new(0,
            [
                new ProjectedAsset(AssetKind.Investments, 5_000m, 0, false),
                new ProjectedAsset(AssetKind.Pension, 5_000m, 0, false)
            ],
            [], 0);

        // Act
        ProjectionYear apart = NetWorthProjector.Project(both, same, ThisMonth, BornIn, 120).Years[^1];
        ProjectionYear alone = NetWorthProjector.Project(Invested(10_000m), same, ThisMonth, BornIn, 120).Years[^1];

        // Assert, holding both is no safer than all of it in one
        using (Assert.Multiple())
        {
            await Assert.That(apart.Low).IsBetween(alone.Low - 0.01m, alone.Low + 0.01m);
            await Assert.That(apart.High).IsBetween(alone.High - 0.01m, alone.High + 0.01m);
        }
    }

    [Test]
    [Arguments(100, 10)]
    [Arguments(10_000, 5)]
    [Arguments(1_000_000, 0)]
    public async Task Project_AGoal_SaysHowManyRunsInTenReachIt(int amount, int expected)
    {
        // Arrange
        ProjectionAssumptions assumptions = AtInflation with { Goal = new ProjectionGoal(amount, 40, false) };

        // Act
        ProjectionOutcome outcome = NetWorthProjector.Project(Invested(10_000m), assumptions, ThisMonth, BornIn, 120);

        // Assert
        await Assert.That(outcome.GoalInTen).IsEqualTo(expected);
    }

    [Test]
    public async Task Project_AGoalWithoutTheHome_DoesntCountIt()
    {
        // Arrange
        ProjectionInputs inputs = new(0, [new ProjectedAsset(AssetKind.Property, 200_000m, 0, true)], [], 0);
        ProjectionGoal goal = new(1_000m, 40, LeavesHomeOut: true);

        // Act
        ProjectionOutcome with = NetWorthProjector.Project(inputs,
            AtInflation with { Goal = goal with { LeavesHomeOut = false } }, ThisMonth, BornIn, 120);

        ProjectionOutcome without = NetWorthProjector.Project(inputs, AtInflation with { Goal = goal }, ThisMonth,
            BornIn, 120);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(with.GoalInTen).IsEqualTo(10);
            await Assert.That(without.GoalInTen).IsEqualTo(0);
        }
    }

    [Test]
    [Arguments(36)]
    [Arguments(60)]
    public async Task Project_AGoalAtAnAgeNotAhead_HasNoChance(int age)
    {
        // Arrange, 36 now and running to 46
        ProjectionAssumptions assumptions = AtInflation with { Goal = new ProjectionGoal(100m, age, false) };

        // Act
        ProjectionOutcome outcome = NetWorthProjector.Project(Invested(10_000m), assumptions, ThisMonth, BornIn, 120);

        // Assert
        await Assert.That(outcome.GoalInTen).IsNull();
    }

    [Test]
    [Arguments(false, 6_000)]
    [Arguments(true, 10_000)]
    public async Task Project_AWithdrawal_IsSpentOrKeptInTodaysMoney(bool isKeptAsCash, int expected)
    {
        // Arrange, taken on turning 37 in 6 months
        ProjectionAssumptions assumptions = AtInflation with
        {
            Withdrawals = [new ProjectionWithdrawal("Deposit", 4_000m, 37, AssetKind.Investments, isKeptAsCash)]
        };

        // Act
        ProjectionOutcome outcome = NetWorthProjector.Project(Invested(10_000m), assumptions, ThisMonth, BornIn, 12);

        // Assert
        await Assert.That(outcome.Years[^1].Middle).IsBetween(expected - 0.01m, expected + 0.01m);
    }

    [Test]
    public async Task Project_AWithdrawalLargerThanItsAssets_TakesTheRestFromCash()
    {
        // Arrange
        ProjectionInputs inputs = Invested(1_000m) with { Cash = 5_000m };

        ProjectionAssumptions assumptions = AtInflation with
        {
            GrowthRates = ProjectionGrowthRates.FollowingInflation with { Investments = 20 },
            Withdrawals = [new ProjectionWithdrawal("Deposit", 4_000m, 37, AssetKind.Investments, false)]
        };

        // Act
        ProjectionOutcome outcome = NetWorthProjector.Project(inputs, assumptions, ThisMonth, BornIn, 120);

        // Assert, the investments are gone so only cash at inflation is left, 6 months' growth on them aside
        await Assert.That(outcome.Years[^1].Middle).IsBetween(2_000m, 2_100m);
    }

    [Test]
    public async Task Project_AWithdrawalAlreadyDue_IsLeftOut()
    {
        // Arrange
        ProjectionAssumptions assumptions = AtInflation with
        {
            Withdrawals = [new ProjectionWithdrawal("Deposit", 4_000m, 36, AssetKind.Investments, false)]
        };

        // Act
        ProjectionOutcome outcome = NetWorthProjector.Project(Invested(10_000m), assumptions, ThisMonth, BornIn, 12);

        // Assert
        await Assert.That(outcome.Years[^1].Middle).IsBetween(9_999.99m, 10_000.01m);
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
    public async Task Project_AddedStaysLevel_BuysLessEachYear()
    {
        // Arrange
        ProjectionInputs inputs = new(0, [new ProjectedAsset(AssetKind.Pension, 0, 1_000m, false)], [], 0);

        // Act
        ProjectionOutcome outcome = NetWorthProjector.Project(inputs, AtInflation with { AddedRises = false },
            ThisMonth, BornIn, 421);

        // Assert, 421,000 paid in is worth about 300,000 of today's money at 2% inflation
        ProjectionBreakdown breakdown = outcome.Breakdown;

        using (Assert.Multiple())
        {
            await Assert.That(breakdown.PaidIntoAssets).IsBetween(302_000m, 303_500m);
            await Assert.That(breakdown.Growth).IsBetween(-0.05m, 0.05m);
        }
    }

    [Test]
    public async Task Project_Breakdown_SaysWhatEachPartAdds()
    {
        // Arrange, a loan paid off after a year with 50 of its last payment over
        ProjectionAssumptions flat = new(0, ProjectionGrowthRates.FollowingInflation with { Pension = 5 },
            AddFreedPayments: true)
        {
            Withdrawals =
            [
                new ProjectionWithdrawal("Car", 300m, 37, AssetKind.Cash, IsKeptAsCash: false),
                new ProjectionWithdrawal("Tax-free cash", 500m, 37, AssetKind.Pension, IsKeptAsCash: true)
            ]
        };

        ProjectionInputs inputs = new(1_000m, [new ProjectedAsset(AssetKind.Pension, 10_000m, 100m, false)],
            [new ProjectedDebt("Car loan", 1_150m, 0, 100m, false)], 20m);

        // Act
        ProjectionOutcome outcome = NetWorthProjector.Project(inputs, flat, ThisMonth, BornIn, 24);

        // Assert
        ProjectionBreakdown breakdown = outcome.Breakdown;

        using (Assert.Multiple())
        {
            await Assert.That(breakdown.Today).IsEqualTo(9_850m);
            await Assert.That(breakdown.PaidIntoAssets).IsEqualTo(2_400m);
            await Assert.That(breakdown.Saved).IsEqualTo(480m);
            await Assert.That(breakdown.DebtsPaidOff).IsEqualTo(1_200m);
            await Assert.That(breakdown.FreedPayments).IsEqualTo(1_200m);
            await Assert.That(breakdown.Withdrawn).IsEqualTo(300m);
            await Assert.That(breakdown.Growth).IsBetween(1_050m, 1_130m);
            await Assert.That(breakdown.End).IsEqualTo(outcome.Years[^1].Middle);
        }
    }

    [Test]
    public async Task Project_BreakdownOfADebtOnly_LeavesNoGrowth()
    {
        // Arrange
        ProjectionInputs inputs = new(0, [], [new ProjectedDebt("Mortgage", 150_000m, 4, 800m, false)], 0);

        // Act
        ProjectionOutcome outcome = NetWorthProjector.Project(inputs, AtInflation, ThisMonth, BornIn, 421);

        // Assert
        await Assert.That(outcome.Breakdown.Growth).IsBetween(-0.05m, 0.05m);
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

    /// <summary>
    /// Only investments, with nothing saved.
    /// </summary>
    private static ProjectionInputs Invested(decimal value) =>
        new(0, [new ProjectedAsset(AssetKind.Investments, value, 0, false)], [], 0);
}
