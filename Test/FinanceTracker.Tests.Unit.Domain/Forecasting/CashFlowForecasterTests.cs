using FinanceTracker.Domain.Forecasting;

namespace FinanceTracker.Tests.Unit.Domain.Forecasting;

[Category("Domain")]
public class CashFlowForecasterTests
{
    private static readonly DateOnly Today = new(2026, 12, 4);
    private static readonly Guid CurrentId = Guid.NewGuid();
    private static readonly Guid SaverId = Guid.NewGuid();
    private static readonly Guid CardId = Guid.NewGuid();
    private static readonly ForecastAccount Current = new(CurrentId, "Current", 1000m, IsSavings: false);
    private static readonly ForecastAccount Saver = new(SaverId, "Saver", 5000m, IsSavings: true);
    private static readonly ForecastAccount Card = new(CardId, "Card", -400m, IsSavings: false);

    [Test]
    public async Task Forecast_NothingExpected_KeepsTodaysBalanceEveryDay()
    {
        // Act
        CashFlowForecast forecast = CashFlowForecaster.Forecast(Inputs(Today.AddDays(2), null, [Current]));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(forecast.Days.Select(static x => x.On))
                .IsEquivalentTo([Today, Today.AddDays(1), Today.AddDays(2)]);

            await Assert.That(forecast.Days.All(static x => x.Balance == 1000m)).IsTrue();
        }
    }

    [Test]
    public async Task Forecast_ItemsLandOnTheirDay()
    {
        // Arrange, rent out on the 6th, pay in on the 8th
        ForecastItem[] items =
        [
            new(Today.AddDays(2), CurrentId, -800m, "Rent", ForecastItemKind.Bill),
            new(Today.AddDays(4), CurrentId, 2000m, "Pay", ForecastItemKind.Pay)
        ];

        // Act
        CashFlowForecast forecast = CashFlowForecaster.Forecast(Inputs(Today.AddDays(5), null, [Current], items));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(forecast.Days.Select(static x => x.Balance))
                .IsEquivalentTo([1000m, 1000m, 200m, 200m, 2200m, 2200m],
                    TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That(forecast.Days[2].Items.Single().Name).IsEqualTo("Rent");
        }
    }

    [Test]
    public async Task Forecast_MoneyMovedToAnotherAccount_IsFollowedThere()
    {
        // Arrange, the card paid off from the current account
        ForecastItem[] items = [new(Today, CurrentId, -400m, "Card payment", ForecastItemKind.Bill, CardId)];

        // Act
        CashFlowForecast forecast = CashFlowForecaster.Forecast(Inputs(Today, null, [Current, Card], items));

        // Assert, the current account down, the card cleared, the total the same
        ForecastDay day = forecast.Days.Single();

        using (Assert.Multiple())
        {
            await Assert.That(day.AccountBalances[CurrentId]).IsEqualTo(600m);
            await Assert.That(day.AccountBalances[CardId]).IsEqualTo(0m);
            await Assert.That(day.Balance).IsEqualTo(600m);
        }
    }

    [Test]
    public async Task Forecast_MovedToAnAccountNotFollowed_LeavesTheirAccounts()
    {
        // Arrange
        ForecastItem[] items = [new(Today, CurrentId, -100m, "Pot", ForecastItemKind.Bill, Guid.NewGuid())];

        // Act
        CashFlowForecast forecast = CashFlowForecaster.Forecast(Inputs(Today, null, [Current], items));

        // Assert
        await Assert.That(forecast.Days.Single().Balance).IsEqualTo(900m);
    }

    [Test]
    public async Task Forecast_ItemsForAccountsNotFollowedOrOutsideTheDays_AreLeftOut()
    {
        // Arrange
        ForecastItem[] items =
        [
            new(Today, Guid.NewGuid(), -100m, "Someone else's", ForecastItemKind.Bill),
            new(Today.AddDays(-1), CurrentId, -100m, "Yesterday", ForecastItemKind.Bill),
            new(Today.AddDays(5), CurrentId, -100m, "Past the end", ForecastItemKind.Bill)
        ];

        // Act
        CashFlowForecast forecast = CashFlowForecaster.Forecast(Inputs(Today.AddDays(1), null, [Current], items));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(forecast.Days.All(static x => x.Balance == 1000m)).IsTrue();
            await Assert.That(forecast.Days.All(static x => x.Items.Count == 0)).IsTrue();
        }
    }

    [Test]
    public async Task Forecast_Spread_IsSharedEvenlyInPenceAndAddsUp()
    {
        // Arrange, 100 over three days
        ForecastSpread food = new("Food", CurrentId, Today, Today.AddDays(2), 100m, ForecastItemKind.Budget);

        // Act
        CashFlowForecast forecast = CashFlowForecaster.Forecast(Inputs(Today.AddDays(3), null, [Current],
            spreads: [food]));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(forecast.Days.Take(3).Select(static x => x.Items.Single().Amount))
                .IsEquivalentTo([-33.33m, -33.33m, -33.34m], TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That(forecast.Days[^1].Balance).IsEqualTo(900m);
            await Assert.That(forecast.Days[^1].Items).IsEmpty();
        }
    }

    [Test]
    public async Task Forecast_SpreadStartingBeforeToday_IsSharedFromToday()
    {
        // Arrange, 90 left for a month that began last week, ending in two days
        ForecastSpread food = new("Food", CurrentId, Today.AddDays(-7), Today.AddDays(2), 90m,
            ForecastItemKind.Budget);

        // Act
        CashFlowForecast forecast = CashFlowForecaster.Forecast(Inputs(Today.AddDays(2), null, [Current],
            spreads: [food]));

        // Assert
        await Assert.That(forecast.Days.Select(static x => x.Balance))
            .IsEquivalentTo([970m, 940m, 910m], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task Forecast_SpreadOfNothing_AddsNothing()
    {
        // Arrange, an overspent budget has nothing left to spread
        ForecastSpread food = new("Food", CurrentId, Today, Today.AddDays(2), 0m, ForecastItemKind.Budget);

        // Act
        CashFlowForecast forecast = CashFlowForecaster.Forecast(Inputs(Today.AddDays(2), null, [Current],
            spreads: [food]));

        // Assert
        await Assert.That(forecast.Days.All(static x => x.Items.Count == 0)).IsTrue();
    }

    [Test]
    public async Task Forecast_SafeToSpend_IsTheLowestBeforePaydayOverTheDaysLeft()
    {
        // Arrange, payday in 10 days, rent takes the current account to 200 on the 3rd day
        DateOnly payday = Today.AddDays(10);

        ForecastItem[] items =
        [
            new(Today.AddDays(2), CurrentId, -800m, "Rent", ForecastItemKind.Bill),
            new(payday, CurrentId, 2000m, "Pay", ForecastItemKind.Pay)
        ];

        // Act
        CashFlowForecast forecast = CashFlowForecaster.Forecast(Inputs(Today.AddDays(30), payday, [Current], items));

        // Assert, 200 over the 10 days to payday
        using (Assert.Multiple())
        {
            await Assert.That(forecast.SpendUntil).IsEqualTo(payday.AddDays(-1));
            await Assert.That(forecast.LowestBalance).IsEqualTo(200m);
            await Assert.That(forecast.LowestOn).IsEqualTo(Today.AddDays(2));
            await Assert.That(forecast.LowestSpendableOn).IsEqualTo(Today.AddDays(2));
            await Assert.That(forecast.SafeToSpendPerDay).IsEqualTo(20m);
            await Assert.That(forecast.GoesBelowZero).IsFalse();
        }
    }

    [Test]
    public async Task Forecast_SafeToSpend_LeavesSavingsOutAsDoesItsLowestPoint()
    {
        // Act, payday in 4 days
        CashFlowForecast forecast = CashFlowForecaster.Forecast(Inputs(Today.AddDays(10), Today.AddDays(4),
            [Current, Saver]));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(forecast.LowestBalance).IsEqualTo(6000m);
            await Assert.That(forecast.LowestSpendableBalance).IsEqualTo(1000m);
            await Assert.That(forecast.SafeToSpendPerDay).IsEqualTo(250m);
        }
    }

    [Test]
    public async Task Forecast_SafeToSpend_TakesTheBufferOff()
    {
        // Act, 1000 less a 200 buffer over 4 days
        CashFlowForecast forecast = CashFlowForecaster.Forecast(Inputs(Today.AddDays(10), Today.AddDays(4),
            [Current]) with { Buffer = 200m });

        // Assert
        await Assert.That(forecast.SafeToSpendPerDay).IsEqualTo(200m);
    }

    [Test]
    public async Task Forecast_GoesBelowZero_HasNothingSafeToSpend()
    {
        // Arrange
        ForecastItem[] items = [new(Today.AddDays(1), CurrentId, -1500m, "Rent", ForecastItemKind.Bill)];

        // Act
        CashFlowForecast forecast = CashFlowForecaster.Forecast(Inputs(Today.AddDays(10), Today.AddDays(4),
            [Current], items));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(forecast.LowestBalance).IsEqualTo(-500m);
            await Assert.That(forecast.GoesBelowZero).IsTrue();
            await Assert.That(forecast.SafeToSpendPerDay).IsEqualTo(0m);
        }
    }

    [Test]
    public async Task Forecast_SpendingAccountsGoBelowZeroWithSavingsToCoverIt_GoesBelowZero()
    {
        // Arrange, rent takes the current account below nothing, the saver would cover it
        ForecastItem[] items = [new(Today.AddDays(1), CurrentId, -1500m, "Rent", ForecastItemKind.Bill)];

        // Act
        CashFlowForecast forecast = CashFlowForecaster.Forecast(Inputs(Today.AddDays(10), Today.AddDays(4),
            [Current, Saver], items));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(forecast.LowestBalance).IsEqualTo(4500m);
            await Assert.That(forecast.LowestSpendableBalance).IsEqualTo(-500m);
            await Assert.That(forecast.GoesBelowZero).IsTrue();
        }
    }

    [Test]
    public async Task Forecast_GoesBelowZero_SaysTheFirstDayItIs()
    {
        // Arrange, rent on the 6th takes it below, a bill on the 7th takes it lower
        ForecastItem[] items =
        [
            new(Today.AddDays(2), CurrentId, -1200m, "Rent", ForecastItemKind.Bill),
            new(Today.AddDays(3), CurrentId, -100m, "Phone", ForecastItemKind.Bill)
        ];

        // Act
        CashFlowForecast forecast = CashFlowForecaster.Forecast(Inputs(Today.AddDays(10), Today.AddDays(5),
            [Current], items));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(forecast.FirstBelowZeroOn).IsEqualTo(Today.AddDays(2));
            await Assert.That(forecast.LowestSpendableOn).IsEqualTo(Today.AddDays(3));
        }
    }

    [Test]
    public async Task Forecast_BelowZeroOnlyAfterPayday_DoesNotGoBelowZero()
    {
        // Arrange
        ForecastItem[] items = [new(Today.AddDays(6), CurrentId, -5000m, "Holiday", ForecastItemKind.Bill)];

        // Act
        CashFlowForecast forecast = CashFlowForecaster.Forecast(Inputs(Today.AddDays(10), Today.AddDays(4),
            [Current], items));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(forecast.FirstBelowZeroOn).IsNull();
            await Assert.That(forecast.GoesBelowZero).IsFalse();
        }
    }

    [Test]
    public async Task Forecast_LowestPoint_OnlyLooksUpToPayday()
    {
        // Arrange, a big bill after payday
        ForecastItem[] items = [new(Today.AddDays(6), CurrentId, -5000m, "Holiday", ForecastItemKind.Bill)];

        // Act
        CashFlowForecast forecast = CashFlowForecaster.Forecast(Inputs(Today.AddDays(10), Today.AddDays(4),
            [Current], items));

        // Assert
        await Assert.That(forecast.LowestBalance).IsEqualTo(1000m);
    }

    [Test]
    public async Task SpendUntil_NoPayday_IsTheEndOfTheMonth()
    {
        // Act
        DateOnly until = CashFlowForecaster.SpendUntil(Inputs(Today.AddMonths(3), null, [Current]));

        // Assert
        await Assert.That(until).IsEqualTo(new DateOnly(2026, 12, 31));
    }

    [Test]
    public async Task SpendUntil_ForecastEndsFirst_IsItsEnd()
    {
        // Act
        DateOnly until = CashFlowForecaster.SpendUntil(Inputs(Today.AddDays(3), Today.AddDays(20), [Current]));

        // Assert
        await Assert.That(until).IsEqualTo(Today.AddDays(3));
    }

    [Test]
    public async Task Forecast_EndsBeforeItStarts_Throws()
    {
        // Act and assert
        await Assert.That(() => CashFlowForecaster.Forecast(Inputs(Today.AddDays(-1), null, [Current])))
            .Throws<ArgumentOutOfRangeException>();
    }

    private static ForecastInputs Inputs(DateOnly until, DateOnly? payday, ForecastAccount[] accounts,
        ForecastItem[]? items = null, ForecastSpread[]? spreads = null) =>
        new(Today, until, payday, accounts, items ?? [], spreads ?? []);
}
