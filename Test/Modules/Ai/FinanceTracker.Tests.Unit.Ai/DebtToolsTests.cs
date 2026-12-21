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
    [Arguments("""{"name":"boat"}""", "boat")]
    // Could be either
    [Arguments("""{"name":"loan"}""", "loan")]
    [Arguments("""{"monthlyPayment":300}""", "monthlyPayment")]
    [Arguments("""{"name":"Car loan","monthlyPayment":0}""", "monthlyPayment")]
    [Arguments("""{"oneOffPayment":1000}""", "oneOffPayment")]
    [Arguments("""{"name":"Car loan","oneOffPayment":-5}""", "oneOffPayment")]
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
