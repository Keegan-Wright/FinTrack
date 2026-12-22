using System.Text.Json;
using FinanceTracker.Contracts.Health;
using FinanceTracker.Contracts.Services;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Ai;

public class HealthToolsTests : AiToolTestBase
{
    private readonly IHealthService _healthService = Substitute.For<IHealthService>();

    public HealthToolsTests()
    {
        Services.AddSingleton(_healthService);
    }

    [Test]
    public async Task GetHealth_GivesEachMonthNewestFirst_WithTodaysRunwayAndPointers()
    {
        // Arrange
        _healthService.GetHealthAsync(Arg.Any<CancellationToken>()).Returns(new HealthFigures
        {
            EasyAccessNow = 3000m,
            RunwayNow = 2.5m,
            RunwayByNeeds = true,
            Pointers = ["Runway under 3 months"],
            Months = [Month(2026, 4, savingsRate: 10), Month(2026, 5, savingsRate: 12)]
        });

        // Act
        JsonElement health = await CallAsync("get_health");

        // Assert
        JsonElement latest = health.GetProperty("months")[0];

        using (Assert.Multiple())
        {
            await Assert.That(health.GetProperty("runwayMonthsNow").GetDecimal()).IsEqualTo(2.5m);
            await Assert.That(health.GetProperty("pointers")[0].GetString()).IsEqualTo("Runway under 3 months");
            await Assert.That(latest.GetProperty("month").GetString()).IsEqualTo("2026-05");
            await Assert.That(latest.GetProperty("savingsRate").GetInt32()).IsEqualTo(12);
            await Assert.That(latest.GetProperty("from").GetString()).IsEqualTo("2026-04-25");
            await Assert.That(health.GetProperty("link").GetString()).IsEqualTo("/");
        }
    }

    [Test]
    public async Task GetHealth_NoFinishedMonths_SaysSo()
    {
        // Arrange
        _healthService.GetHealthAsync(Arg.Any<CancellationToken>()).Returns(new HealthFigures());

        // Act
        JsonElement health = await CallAsync("get_health");

        // Assert
        await Assert.That(health.GetProperty("note").GetString()).Contains("no finished months");
    }

    private static HealthMonth Month(int year, int month, int savingsRate) => new()
    {
        Year = year,
        MonthNumber = month,
        Start = new DateOnly(year, month, 25).AddMonths(-1),
        End = new DateOnly(year, month, 24),
        MoneyIn = 2000m,
        Saved = 2000m * savingsRate / 100,
        SavingsRate = savingsRate
    };
}
