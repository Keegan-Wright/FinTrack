using FinanceTracker.Domain.Debts;

namespace FinanceTracker.Tests.Unit.Domain.Debts;

[Category("Domain")]
public class DebtPayoffPlannerTests
{
    private static readonly DateOnly Today = new(2026, 12, 22);

    [Test]
    public async Task Plan_OneDebtAndNoExtra_MatchesItsOwnForecast()
    {
        // Arrange
        DebtToPlan loan = new(Guid.NewGuid(), 1200m, 12m, 100m);

        // Act
        DebtPayoffPlan plan = DebtPayoffPlanner.Plan([loan], 0m, PayoffStrategy.Avalanche, Today);

        // Assert
        DebtForecast forecast = DebtCalculator.Forecast(1200m, 12m, 100m, Today);

        using (Assert.Multiple())
        {
            await Assert.That(plan.Debts[0].Forecast).IsEqualTo(forecast);
            await Assert.That(plan.DebtFreeOn).IsEqualTo(forecast.PaidOffOn);
            await Assert.That(plan.Interest).IsEqualTo(forecast.Interest);
        }
    }

    [Test]
    public async Task Plan_ADebtClears_ItsPaymentMovesToTheNext()
    {
        // Arrange, 300 clears in 3 months, then 1000 has 700 left and gets 200 a month
        DebtToPlan small = new(Guid.NewGuid(), 300m, 0m, 100m);
        DebtToPlan large = new(Guid.NewGuid(), 1000m, 0m, 100m);

        // Act
        DebtPayoffPlan plan = DebtPayoffPlanner.Plan([large, small], 0m, PayoffStrategy.Snowball, Today);
        DebtPayoffPlan asTheyAre = DebtPayoffPlanner.AsTheyAre([large, small], Today);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(plan.Debts[0].Id).IsEqualTo(small.Id);
            await Assert.That(plan.Debts[0].Forecast.Months).IsEqualTo(3);
            await Assert.That(plan.Debts[1].Forecast.Months).IsEqualTo(7);
            await Assert.That(plan.Months).IsEqualTo(7);
            await Assert.That(plan.DebtFreeOn).IsEqualTo(Today.AddMonths(7));
            await Assert.That(asTheyAre.Months).IsEqualTo(10);
        }
    }

    [Test]
    public async Task Plan_ADebtClearsPartWayThroughAMonth_WhatsOverGoesToTheNextThatMonth()
    {
        // Arrange, month 2 pays the last 50 of the small one and 150 off the large one, leaving 750
        DebtToPlan small = new(Guid.NewGuid(), 150m, 0m, 100m);
        DebtToPlan large = new(Guid.NewGuid(), 1000m, 0m, 100m);

        // Act
        DebtPayoffPlan plan = DebtPayoffPlanner.Plan([small, large], 0m, PayoffStrategy.Snowball, Today);

        // Assert, 750 at 200 a month clears in month 6
        using (Assert.Multiple())
        {
            await Assert.That(plan.Debts[0].Forecast.Months).IsEqualTo(2);
            await Assert.That(plan.Debts[1].Forecast.Months).IsEqualTo(6);
        }
    }

    [Test]
    public async Task Plan_Extra_GoesToTheFirstDebtInTheOrder()
    {
        // Arrange, the extra 100 doubles what the small one gets
        DebtToPlan small = new(Guid.NewGuid(), 400m, 0m, 100m);
        DebtToPlan large = new(Guid.NewGuid(), 1000m, 0m, 100m);

        // Act
        DebtPayoffPlan plan = DebtPayoffPlanner.Plan([small, large], 100m, PayoffStrategy.Snowball, Today);

        // Assert, the large one has 800 left after month 2, then 300 a month
        using (Assert.Multiple())
        {
            await Assert.That(plan.Debts[0].Forecast.Months).IsEqualTo(2);
            await Assert.That(plan.Debts[1].Forecast.Months).IsEqualTo(5);
        }
    }

    [Test]
    public async Task Plan_Extra_IsInTheFirstDebtsFirstMonth()
    {
        // Arrange
        DebtToPlan small = new(Guid.NewGuid(), 400m, 0m, 100m);
        DebtToPlan large = new(Guid.NewGuid(), 1000m, 0m, 100m);

        // Act
        DebtPayoffPlan plan = DebtPayoffPlanner.Plan([small, large], 100m, PayoffStrategy.Snowball, Today);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(plan.Debts.Single(x => x.Id == small.Id).FirstMonth).IsEqualTo(200m);
            await Assert.That(plan.Debts.Single(x => x.Id == large.Id).FirstMonth).IsEqualTo(100m);
        }
    }

    [Test]
    public async Task Plan_ExtraMoreThanTheFirstOwes_SpillsIntoTheNextsFirstMonth()
    {
        // Arrange, the small one only needs 150 of the 200 it could have
        DebtToPlan small = new(Guid.NewGuid(), 150m, 0m, 100m);
        DebtToPlan large = new(Guid.NewGuid(), 1000m, 0m, 100m);

        // Act
        DebtPayoffPlan plan = DebtPayoffPlanner.Plan([small, large], 100m, PayoffStrategy.Snowball, Today);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(plan.Debts.Single(x => x.Id == small.Id).FirstMonth).IsEqualTo(150m);
            await Assert.That(plan.Debts.Single(x => x.Id == large.Id).FirstMonth).IsEqualTo(150m);
        }
    }

    [Test]
    public async Task Plan_Avalanche_ExtraGoesToTheDearestDebtStillOwed()
    {
        // Arrange
        DebtToPlan cleared = new(Guid.NewGuid(), 0m, 30m, 0m);
        DebtToPlan card = new(Guid.NewGuid(), 3000m, 24m, 90m);
        DebtToPlan loan = new(Guid.NewGuid(), 1000m, 6m, 50m);

        // Act
        DebtPayoffPlan avalanche = DebtPayoffPlanner.Plan([loan, cleared, card], 50m, PayoffStrategy.Avalanche, Today);
        DebtPayoffPlan snowball = DebtPayoffPlanner.Plan([loan, cleared, card], 50m, PayoffStrategy.Snowball, Today);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(avalanche.ExtraGoesTo).IsEqualTo(card.Id);
            await Assert.That(snowball.ExtraGoesTo).IsEqualTo(loan.Id);
        }
    }

    [Test]
    public async Task Plan_NothingOwed_ExtraGoesNowhere()
    {
        // Arrange
        DebtToPlan cleared = new(Guid.NewGuid(), 0m, 30m, 0m);

        // Act
        DebtPayoffPlan plan = DebtPayoffPlanner.Plan([cleared], 50m, PayoffStrategy.Avalanche, Today);

        // Assert
        await Assert.That(plan.ExtraGoesTo).IsNull();
    }

    [Test]
    public async Task Plan_Avalanche_PaysLessInterestThanSnowball()
    {
        // Arrange, the dearer debt is the bigger one
        DebtToPlan card = new(Guid.NewGuid(), 3000m, 24m, 90m);
        DebtToPlan loan = new(Guid.NewGuid(), 1000m, 6m, 50m);

        // Act
        DebtPayoffPlan avalanche = DebtPayoffPlanner.Plan([card, loan], 200m, PayoffStrategy.Avalanche, Today);
        DebtPayoffPlan snowball = DebtPayoffPlanner.Plan([card, loan], 200m, PayoffStrategy.Snowball, Today);

        // Assert, snowball clears the smaller loan first, avalanche the card first
        using (Assert.Multiple())
        {
            await Assert.That(avalanche.Interest!.Value).IsLessThan(snowball.Interest!.Value);
            await Assert.That(snowball.Debts[0].Id).IsEqualTo(loan.Id);
            await Assert.That(avalanche.Debts[0].Id).IsEqualTo(card.Id);
        }
    }

    [Test]
    public async Task Plan_ADebtGrowsFasterThanItsPaid_IsNeverDebtFree()
    {
        // Arrange, 1% a month on 5000 is more than the 10 paid
        DebtToPlan growing = new(Guid.NewGuid(), 5000m, 12m, 10m);
        DebtToPlan loan = new(Guid.NewGuid(), 100m, 0m, 50m);

        // Act
        DebtPayoffPlan plan = DebtPayoffPlanner.Plan([growing, loan], 0m, PayoffStrategy.Avalanche, Today);

        // Assert, the loan clears and its 50 moves on, which still clears the growing one in time
        await Assert.That(plan.IsNeverDebtFree).IsFalse();
    }

    [Test]
    public async Task Plan_NothingIsEverPaid_IsNeverDebtFree()
    {
        // Arrange
        DebtToPlan growing = new(Guid.NewGuid(), 5000m, 12m, 10m);

        // Act
        DebtPayoffPlan plan = DebtPayoffPlanner.Plan([growing], 0m, PayoffStrategy.Avalanche, Today);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(plan.IsNeverDebtFree).IsTrue();
            await Assert.That(plan.Interest).IsNull();
            await Assert.That(plan.Debts[0].Forecast.IsNeverPaidOff).IsTrue();
        }
    }

    [Test]
    public async Task Plan_NothingOwed_IsPaidOffToday()
    {
        // Arrange
        DebtToPlan cleared = new(Guid.NewGuid(), 0m, 10m, 50m);

        // Act
        DebtPayoffPlan plan = DebtPayoffPlanner.Plan([cleared], 0m, PayoffStrategy.Snowball, Today);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(plan.DebtFreeOn).IsEqualTo(Today);
            await Assert.That(plan.Debts[0].Forecast).IsEqualTo(new DebtForecast(Today, 0, 0));
        }
    }

    [Test]
    public async Task Plan_NoDebts_IsDebtFreeToday()
    {
        // Act
        DebtPayoffPlan plan = DebtPayoffPlanner.Plan([], 100m, PayoffStrategy.Snowball, Today);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(plan.DebtFreeOn).IsEqualTo(Today);
            await Assert.That(plan.Months).IsEqualTo(0);
            await Assert.That(plan.Debts).IsEmpty();
        }
    }

    [Test]
    public async Task Plan_NegativeExtra_Throws()
    {
        // Arrange
        DebtToPlan loan = new(Guid.NewGuid(), 1000m, 5m, 100m);

        // Act and assert
        await Assert.That(() => DebtPayoffPlanner.Plan([loan], -1m, PayoffStrategy.Snowball, Today))
            .Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task AsTheyAre_EachDebtKeepsItsOwnForecast()
    {
        // Arrange
        DebtToPlan card = new(Guid.NewGuid(), 3000m, 24m, 90m);
        DebtToPlan loan = new(Guid.NewGuid(), 1000m, 6m, 50m);

        // Act
        DebtPayoffPlan plan = DebtPayoffPlanner.AsTheyAre([card, loan], Today);

        // Assert, in the order they clear
        DebtForecast cardForecast = DebtCalculator.Forecast(3000m, 24m, 90m, Today);
        DebtForecast loanForecast = DebtCalculator.Forecast(1000m, 6m, 50m, Today);

        using (Assert.Multiple())
        {
            await Assert.That(plan.Debts[0]).IsEqualTo(new PlannedDebt(loan.Id, loanForecast) { FirstMonth = 50m });
            await Assert.That(plan.Debts[1]).IsEqualTo(new PlannedDebt(card.Id, cardForecast) { FirstMonth = 90m });
            await Assert.That(plan.Interest).IsEqualTo(cardForecast.Interest + loanForecast.Interest);
            await Assert.That(plan.ExtraGoesTo).IsNull();
        }
    }
}
