using System.Text.Json;
using FinanceTracker.Contracts.Debts;
using FinanceTracker.Contracts.Services;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Ai;

public class DebtToolsTests : AiToolTestBase
{
    private static readonly Debt CarLoan = Debt("Car loan");
    private static readonly Debt HomeLoan = Debt("Home loan");

    private readonly IDebtsService _debtsService = Substitute.For<IDebtsService>();

    public DebtToolsTests()
    {
        Services.AddSingleton(_debtsService);

        _debtsService.GetDebtsAsync(Arg.Any<CancellationToken>())
            .Returns(_ => new[] { CarLoan, HomeLoan }.ToAsyncEnumerable());

        _debtsService.GetDebtAsync(CarLoan.Id, Arg.Any<CancellationToken>()).Returns(new DebtDetail
        {
            Debt = CarLoan,
            Payments = Enumerable.Range(1, 25)
                .Select(x => new DebtPaymentItem
                {
                    Description = $"Payment {x}", AccountName = "Current", Amount = 250m, PaidAt = Now.AddMonths(-x)
                })
                .ToList(),
            History = [new DebtBalancePoint { On = new DateOnly(2026, 5, 31), Owed = 8250m }]
        });

        _debtsService.ForecastAsync(CarLoan.Id, 300m, 0m, Arg.Any<CancellationToken>()).Returns(new DebtForecast
        {
            PaidOffOn = new DateOnly(2028, 12, 1), Months = 30, Interest = 700m
        });
    }

    [Test]
    public async Task WithoutAName_ListsThemWithNoDetails()
    {
        // Act
        JsonElement debts = await CallAsync("get_debts");

        // Assert
        await _debtsService.DidNotReceiveWithAnyArgs().GetDebtAsync(Guid.Empty, CancellationToken.None);

        using (Assert.Multiple())
        {
            await Assert.That(debts.GetProperty("totalOwed").GetDecimal()).IsEqualTo(16000m);

            await Assert.That(debts.GetProperty("debts")[0].GetProperty("paidOffOn").GetString())
                .IsEqualTo("2029-02-01");

            await Assert.That(debts.TryGetProperty("details", out _)).IsFalse();
        }
    }

    [Test]
    [Arguments("car loan")]
    [Arguments("car")]
    public async Task Named_HasItsPaymentsAndHistory(string name)
    {
        // Act
        JsonElement details = (await CallAsync("get_debts", new { name })).GetProperty("details");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(details.GetProperty("name").GetString()).IsEqualTo("Car loan");
            await Assert.That(details.GetProperty("payments").GetArrayLength()).IsEqualTo(20);
            await Assert.That(details.GetProperty("morePaymentsThanShown").GetBoolean()).IsTrue();
            await Assert.That(details.GetProperty("history")[0].GetProperty("owed").GetDecimal()).IsEqualTo(8250m);
            await Assert.That(details.TryGetProperty("atAnotherPayment", out _)).IsFalse();
        }
    }

    [Test]
    public async Task AnotherPayment_SaysWhenItWouldBePaidOff()
    {
        // Act
        JsonElement debts = await CallAsync("get_debts", new { name = "Car loan", monthlyPayment = 300 });

        // Assert
        JsonElement other = debts.GetProperty("details").GetProperty("atAnotherPayment");

        using (Assert.Multiple())
        {
            await Assert.That(other.GetProperty("paidOffOn").GetString()).IsEqualTo("2028-12-01");
            await Assert.That(other.GetProperty("monthsLeft").GetInt32()).IsEqualTo(30);
        }
    }

    [Test]
    public async Task ALumpSum_KeepsTheMonthlyPayment_AndSaysWhenItWouldBePaidOff()
    {
        // Arrange
        _debtsService.ForecastAsync(CarLoan.Id, 250m, 2_000m, Arg.Any<CancellationToken>()).Returns(new DebtForecast
        {
            PaidOffOn = new DateOnly(2028, 4, 1), Months = 22, Interest = 500m
        });

        // Act
        JsonElement debts = await CallAsync("get_debts", new { name = "Car loan", oneOffPayment = 2000 });

        // Assert
        JsonElement other = debts.GetProperty("details").GetProperty("atAnotherPayment");

        using (Assert.Multiple())
        {
            await Assert.That(other.GetProperty("monthlyPayment").GetDecimal()).IsEqualTo(250m);
            await Assert.That(other.GetProperty("oneOffPayment").GetDecimal()).IsEqualTo(2_000m);
            await Assert.That(other.GetProperty("paidOffOn").GetString()).IsEqualTo("2028-04-01");
        }
    }

    [Test]
    public async Task AMortgage_HasWhenItsDealEnds()
    {
        // Arrange
        Debt mortgage = new()
        {
            Id = Guid.NewGuid(), Name = "Mortgage", Owed = 180_000m, MonthlyPayment = 900m,
            StartingBalance = 200_000m, Forecast = new DebtForecast(), IsMortgage = true,
            DealEndsOn = new DateOnly(2027, 3, 31)
        };

        _debtsService.GetDebtsAsync(Arg.Any<CancellationToken>()).Returns(_ => new[] { mortgage }.ToAsyncEnumerable());

        // Act
        JsonElement debts = await CallAsync("get_debts");

        // Assert
        await Assert.That(debts.GetProperty("debts")[0].GetProperty("dealEndsOn").GetString()).IsEqualTo("2027-03-31");
    }

    [Test]
    public async Task PlanExtraZero_GivesTheSavedPlan()
    {
        // Arrange
        SavedPlan(extra: 100m);

        // Act
        JsonElement plan = (await CallAsync("get_debts", new { planExtra = 0 })).GetProperty("plan");

        // Assert
        await _debtsService.DidNotReceive().GetPayoffPlanAsync(Arg.Is<DebtPayoffSettings?>(x => x != null),
            Arg.Any<CancellationToken>());

        using (Assert.Multiple())
        {
            await Assert.That(plan.GetProperty("isSaved").GetBoolean()).IsTrue();
            await Assert.That(plan.GetProperty("extra").GetDecimal()).IsEqualTo(100m);
            await Assert.That(plan.GetProperty("chosen").GetString()).IsEqualTo("smallest balance first");
            await Assert.That(plan.GetProperty("extraGoesTo").GetString()).IsEqualTo("Car loan");
            await Assert.That(plan.GetProperty("smallestBalanceFirst").GetProperty("months").GetInt32()).IsEqualTo(30);
            await Assert.That(plan.GetProperty("order")[0].GetProperty("thisMonth").GetDecimal()).IsEqualTo(350m);
        }
    }

    [Test]
    public async Task PlanExtra_TriesItOnTheSavedChoice()
    {
        // Arrange
        SavedPlan(extra: 100m);

        // Act
        JsonElement plan = (await CallAsync("get_debts", new { planExtra = 300 })).GetProperty("plan");

        // Assert
        await _debtsService.Received().GetPayoffPlanAsync(
            Arg.Is<DebtPayoffSettings?>(x => x != null && x.Extra == 300m && x.Strategy == PayoffStrategy.Snowball),
            Arg.Any<CancellationToken>());

        using (Assert.Multiple())
        {
            await Assert.That(plan.GetProperty("isSaved").GetBoolean()).IsFalse();
            await Assert.That(plan.GetProperty("extra").GetDecimal()).IsEqualTo(300m);
        }
    }

    [Test]
    public async Task WithoutPlanExtra_HasNoPlan()
    {
        // Act
        JsonElement debts = await CallAsync("get_debts");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(debts.TryGetProperty("plan", out _)).IsFalse();

            await _debtsService.DidNotReceiveWithAnyArgs().GetPayoffPlanAsync(null, CancellationToken.None);
        }
    }

    [Test]
    [Arguments("""{"name":"boat"}""", "boat")]
    // Could be either
    [Arguments("""{"name":"loan"}""", "loan")]
    [Arguments("""{"monthlyPayment":300}""", "monthlyPayment")]
    [Arguments("""{"name":"Car loan","monthlyPayment":0}""", "monthlyPayment")]
    [Arguments("""{"oneOffPayment":1000}""", "oneOffPayment")]
    [Arguments("""{"name":"Car loan","oneOffPayment":-5}""", "oneOffPayment")]
    [Arguments("""{"planExtra":-1}""", "planExtra")]
    public async Task Unclear_IsRefusedWithTheNames(string arguments, string expected)
    {
        // Act
        JsonElement refusal = await CallAsync("get_debts", JsonSerializer.Deserialize<JsonElement>(arguments));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(refusal.GetProperty("problem").GetString()).Contains(expected);
            await Assert.That(refusal.GetProperty("names").GetArrayLength()).IsEqualTo(2);
        }
    }

    [Test]
    public async Task ACardsName_IsRefusedSayingItsAnAccount()
    {
        // Arrange
        HasAccounts(Account("Rewards card", "Example Bank"));

        // Act
        JsonElement refusal = await CallAsync("get_debts", new { name = "rewards card" });

        // Assert
        await Assert.That(refusal.GetProperty("problem").GetString()).Contains("Call list_accounts");
    }

    /// <summary>
    /// Smallest balance first with <paramref name="extra"/> saved, the car loan first. Whatever's tried comes back
    /// with its own settings.
    /// </summary>
    private void SavedPlan(decimal extra)
    {
        DebtPayoffSettings saved = new() { Strategy = PayoffStrategy.Snowball, Extra = extra };

        _debtsService.GetPayoffPlanAsync(Arg.Any<DebtPayoffSettings?>(), Arg.Any<CancellationToken>())
            .Returns(x => Plan(x.Arg<DebtPayoffSettings?>() ?? saved));
    }

    private static DebtPayoffPlan Plan(DebtPayoffSettings settings)
    {
        DebtPayoffItem car = new()
        {
            DebtId = CarLoan.Id,
            Name = CarLoan.Name,
            ThisMonth = 350m,
            Forecast = new DebtForecast { PaidOffOn = new DateOnly(2027, 11, 1), Months = 12 }
        };

        DebtPayoffOutcome way = new()
        {
            DebtFreeOn = new DateOnly(2028, 12, 1),
            Months = 30,
            Interest = 700m,
            ExtraGoesTo = CarLoan.Id,
            Debts = [car]
        };

        return new DebtPayoffPlan { Settings = settings, Avalanche = way, Snowball = way, AsTheyAre = way };
    }

    private static Debt Debt(string name) => new()
    {
        Id = Guid.NewGuid(),
        Name = name,
        Owed = 8000m,
        MonthlyPayment = 250m,
        StartingBalance = 10000m,
        Forecast = new DebtForecast { PaidOffOn = new DateOnly(2029, 2, 1), Interest = 900m }
    };
}
