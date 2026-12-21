using System.Text.Json;
using FinanceTracker.Contracts.Forecasting;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Tests.Unit.Shared;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Ai;

public class ForecastToolsTests : AiToolTestBase
{
    private static readonly DateOnly Today = new(2026, 12, 4);
    private static readonly Guid CurrentId = Guid.NewGuid();
    private static readonly Guid CardId = Guid.NewGuid();

    private readonly IForecastService _forecastService = Substitute.For<IForecastService>();

    public ForecastToolsTests() => Services.AddSingleton(_forecastService);

    [Test]
    public async Task Forecast_GivesSafeToSpendAndTheDaysWithMoneyUntilPayday()
    {
        // Arrange, food spread every day, the card paid on the 6th, pay on the 8th
        using CultureScope culture = new("en-GB");

        Returns(Forecast(Today.AddDays(4), Day(0, 980m, Food()), Day(1, 960m, Food()),
            Day(2, 760m, Food(), new ForecastDayItem
            {
                Name = "Card", Amount = -200m, Kind = ForecastItemKind.Bill, AccountId = CurrentId,
                MovedToAccountId = CardId
            }),
            Day(3, 740m, Food()),
            Day(4, 2740m, new ForecastDayItem
            {
                Name = "Payer", Amount = 2000m, Kind = ForecastItemKind.Pay, AccountId = CurrentId
            })));

        // Act
        JsonElement forecast = await CallAsync("get_cash_flow_forecast");

        // Assert, up to the day before payday, the last day kept though it only has food
        JsonElement[] days = [.. forecast.GetProperty("days").EnumerateArray()];

        using (Assert.Multiple())
        {
            await Assert.That(forecast.GetProperty("safeToSpendPerDay").GetDecimal()).IsEqualTo(185m);
            await Assert.That(forecast.GetProperty("lowestBalance").GetDecimal()).IsEqualTo(740m);
            await Assert.That(forecast.GetProperty("nextPayday").GetString()).IsEqualTo("2026-12-08");
            await Assert.That(forecast.GetProperty("currency").GetString()).IsEqualTo("GBP");

            await Assert.That(days.Select(static x => x.GetProperty("date").GetString()!))
                .IsEquivalentTo(["2026-12-06", "2026-12-07"]);

            await Assert.That(days[0].GetProperty("money")[0].GetProperty("movedTo").GetString()).IsEqualTo("Card");

            await Assert.That(days[0].GetProperty("money")[0].GetProperty("account").GetString())
                .IsEqualTo("Current");

            await Assert.That(days[0].GetProperty("budgetSpending").GetDecimal()).IsEqualTo(20m);
            await Assert.That(forecast.GetProperty("note").GetString()).DoesNotContain("hasn't picked up");
        }
    }

    [Test]
    public async Task Forecast_UntilAsked_GivesTheDaysUpToIt()
    {
        // Arrange
        Returns(Forecast(Today.AddDays(4), Day(0, 1000m), Day(1, 1000m), Day(2, 1000m), Day(3, 1000m),
            Day(4, 3000m, new ForecastDayItem
            {
                Name = "Payer", Amount = 2000m, Kind = ForecastItemKind.Pay, AccountId = CurrentId
            })));

        // Act
        JsonElement forecast = await CallAsync("get_cash_flow_forecast", new { until = "2027-01-31" });

        // Assert, past the end of the forecast is its end
        JsonElement[] days = [.. forecast.GetProperty("days").EnumerateArray()];

        await Assert.That(days.Select(static x => x.GetProperty("date").GetString()!))
            .IsEquivalentTo(["2026-12-08"]);
    }

    [Test]
    public async Task Forecast_NoPay_SaysSo()
    {
        // Arrange
        Returns(Forecast(null, Day(0, 1000m)));

        // Act
        JsonElement forecast = await CallAsync("get_cash_flow_forecast");

        // Assert
        await Assert.That(forecast.GetProperty("note").GetString()).Contains("hasn't picked up the user's pay");
    }

    [Test]
    public async Task Forecast_NoAccounts_SaysThereIsNothingToForecast()
    {
        // Arrange
        Returns(new CashFlowForecast { Days = [Day(0, 0m)] });

        // Act
        JsonElement forecast = await CallAsync("get_cash_flow_forecast");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(forecast.GetProperty("note").GetString()).Contains("no accounts connected");
            await Assert.That(forecast.GetProperty("days").GetArrayLength()).IsEqualTo(0);
        }
    }

    private void Returns(CashFlowForecast forecast) =>
        _forecastService.GetForecastAsync(Arg.Any<CancellationToken>()).Returns(forecast);

    private static CashFlowForecast Forecast(DateOnly? payday, params ForecastDay[] days) => new()
    {
        Accounts =
        [
            new ForecastAccount { AccountId = CurrentId, Name = "Current" },
            new ForecastAccount { AccountId = CardId, Name = "Card" }
        ],
        Days = [.. days],
        NextPayday = payday,
        SpendUntil = payday?.AddDays(-1) ?? new DateOnly(2026, 12, 31),
        SafeToSpendPerDay = 185m,
        LowestBalance = 5_740m,
        LowestOn = Today.AddDays(3),
        LowestSpendableBalance = 740m,
        LowestSpendableOn = Today.AddDays(3)
    };

    private static ForecastDay Day(int daysAhead, decimal balance, params ForecastDayItem[] items) => new()
    {
        Date = Today.AddDays(daysAhead), Balance = balance, SpendableBalance = balance, Items = [.. items]
    };

    private static ForecastDayItem Food() =>
        new() { Name = "Food", Amount = -20m, Kind = ForecastItemKind.Budget, AccountId = CurrentId };
}
