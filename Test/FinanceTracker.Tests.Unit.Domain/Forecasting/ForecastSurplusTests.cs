using FinanceTracker.Domain.Forecasting;

namespace FinanceTracker.Tests.Unit.Domain.Forecasting;

[Category("Domain")]
public class ForecastSurplusTests
{
    private static readonly DateOnly Today = new(2026, 12, 4);
    private static readonly Guid CurrentId = Guid.NewGuid();
    private static readonly Guid SaverId = Guid.NewGuid();

    [Test]
    public async Task PerMonth_IsWhatTheAccountsGainAMonth()
    {
        // Arrange, 365 days gaining 1,200 between them
        ForecastInputs inputs = Inputs([new ForecastItem(Today.AddDays(10), CurrentId, 1_200m, "Pay",
            ForecastItemKind.Pay)]);

        // Act
        decimal surplus = ForecastSurplus.PerMonth(inputs, CashFlowForecaster.Forecast(inputs));

        // Assert, 1,200 over 365 days is 100 a month near enough
        await Assert.That(surplus).IsEqualTo(100.07m);
    }

    [Test]
    public async Task PerMonth_MovesBetweenTheirAccounts_DontChangeIt()
    {
        // Arrange
        ForecastInputs inputs = Inputs([new ForecastItem(Today.AddDays(10), CurrentId, -500m, "Saving",
            ForecastItemKind.PaydaySplit, SaverId)]);

        // Act
        decimal surplus = ForecastSurplus.PerMonth(inputs, CashFlowForecaster.Forecast(inputs));

        // Assert
        await Assert.That(surplus).IsEqualTo(0m);
    }

    private static ForecastInputs Inputs(IReadOnlyList<ForecastItem> items) =>
        new(Today, Today.AddDays(364), null,
            [new ForecastAccount(CurrentId, "Current", 1_000m, false), new ForecastAccount(SaverId, "Saver", 0m, true)],
            items, []);
}
