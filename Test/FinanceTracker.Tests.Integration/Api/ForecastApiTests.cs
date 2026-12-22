using System.Net;
using FinanceTracker.Contracts;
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

    [Test]
    public async Task ChangeKeepAtLeast_SavesIt_AndBelowZeroIsABadRequest()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        IForecastService service = ApiFor(user).Get<IForecastService>();

        // Act
        CashFlowForecast changed =
            await service.ChangeKeepAtLeastAsync(new ChangeKeepAtLeast { Amount = 75m }, CancellationToken);

        HttpRequestException? exception = await Assert.ThrowsAsync<HttpRequestException>(() =>
            service.ChangeKeepAtLeastAsync(new ChangeKeepAtLeast { Amount = -1m }, CancellationToken));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(changed.KeepAtLeast).IsEqualTo(75m);
            await Assert.That((await service.GetForecastAsync(CancellationToken)).KeepAtLeast).IsEqualTo(75m);
            await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        }
    }

    [Test]
    public async Task WhatIf_ASpendOnce_ComparesWithNow_AndAChangeMissingWhatItNeedsIsABadRequest()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();

        await Scenario.Do(s => s.BankConnectionScenario.WithConnection("bank", user.Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank", static (userId, connectionId) =>
                new BankAccount(userId, connectionId, "main-1", "TRANSACTION", "Main", "GBP")))
            .Do(s => s.BankAccountScenario.WithBalance("main", new AccountBalance(500m, 500m, DateTime.UtcNow)));

        IForecastService service = ApiFor(user).Get<IForecastService>();
        DateOnly today = (await service.GetForecastAsync(CancellationToken)).Days[0].Date;

        // Act
        WhatIfResult result = await service.WhatIfAsync(new TryWhatIf
        {
            Changes = [new ScenarioChange { Kind = ScenarioChangeKind.OneOffSpend, Amount = 200m, On = today }]
        }, CancellationToken);

        HttpRequestException? exception = await Assert.ThrowsAsync<HttpRequestException>(() =>
            service.WhatIfAsync(new TryWhatIf
            {
                Changes = [new ScenarioChange { Kind = ScenarioChangeKind.CancelBill }]
            }, CancellationToken));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result.Before.LowestAhead).IsEqualTo(500m);
            await Assert.That(result.After.LowestAhead).IsEqualTo(300m);
            await Assert.That(result.Forecast.Days[0].Balance).IsEqualTo(300m);
            await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        }
    }

    [Test]
    public async Task Scenarios_SavedRenamedAndDeleted_AndSomeoneElsesAreNotFound()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        SignedInUser other = await RegisterUserAsync();
        IForecastScenariosService service = ApiFor(user).Get<IForecastScenariosService>();
        IForecastScenariosService theirs = ApiFor(other).Get<IForecastScenariosService>();
        SaveForecastScenario save = new()
        {
            Name = "Sofa",
            Changes =
            [
                new ScenarioChange
                {
                    Kind = ScenarioChangeKind.OneOffSpend, Amount = 800m, On = new DateOnly(2026, 12, 20),
                    Name = "Sofa"
                }
            ]
        };

        // Act
        ForecastScenario added = await service.AddScenarioAsync(save, CancellationToken);
        save.Name = "New sofa";
        ForecastScenario renamed = await service.UpdateScenarioAsync(added.Id, save, CancellationToken);

        List<ForecastScenario> listed = await service.GetScenariosAsync(CancellationToken)
            .ToListAsync(CancellationToken);

        NotFoundException? notTheirs = await Assert.ThrowsAsync<NotFoundException>(() =>
            theirs.DeleteScenarioAsync(added.Id, CancellationToken));

        await service.DeleteScenarioAsync(added.Id, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(renamed.Name).IsEqualTo("New sofa");
            await Assert.That(listed.Single().Changes.Single().Amount).IsEqualTo(800m);
            await Assert.That(notTheirs).IsNotNull();

            await Assert.That(await service.GetScenariosAsync(CancellationToken).ToListAsync(CancellationToken))
                .IsEmpty();
        }
    }
}
