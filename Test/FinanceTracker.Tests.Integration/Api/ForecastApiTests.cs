using FinanceTracker.Contracts.Forecasting;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Tests.Integration.Http;
using FinanceTracker.Tests.Unit.Shared.Scenarios;

namespace FinanceTracker.Tests.Integration.Api;

public class ForecastApiTests : IntegrationTestBase
{
    [Test]
    public async Task GetForecast_AnAccount_ForecastsItsBalanceForThreeMonths()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        await Scenario.Do(s => s.BankConnectionScenario.WithConnection("bank", user.Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank", static (userId, connectionId) =>
                new BankAccount(userId, connectionId, "main-1", "TRANSACTION", "Main", "GBP")))
            .Do(s => s.BankAccountScenario.WithBalance("main", new AccountBalance(500m, 500m, DateTime.UtcNow)));
        IForecastService service = ApiFor(user).Get<IForecastService>();

        // Act
        CashFlowForecast forecast = await service.GetForecastAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(forecast.Accounts.Single().Name).IsEqualTo("Main");
            await Assert.That(forecast.Days.Count).IsGreaterThanOrEqualTo(89);
            await Assert.That(forecast.Days.All(static x => x.Balance == 500m)).IsTrue();
            await Assert.That(forecast.SafeToSpendPerDay).IsGreaterThan(0m);
        }
    }
}
