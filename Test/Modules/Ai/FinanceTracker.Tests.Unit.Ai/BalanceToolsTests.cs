using System.Text.Json;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Infrastructure.Common.Accounts;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Ai;

public class BalanceToolsTests : AiToolTestBase
{
    private static readonly AccountInfo Current = Account("Current", "Example Bank");
    private static readonly AccountInfo Other = Account("Current", "Other Bank");

    private readonly INetWorthService _netWorthService = Substitute.For<INetWorthService>();

    public BalanceToolsTests()
    {
        Services.AddSingleton(_netWorthService);
        HasAccounts(Current, Other);

        _netWorthService.GetBalanceHistoriesAsync(null, Arg.Any<CancellationToken>()).Returns(_ => new[]
        {
            new AccountBalanceHistory
            {
                AccountId = Current.Id,
                Points =
                [
                    Point(new DateOnly(2026, 4, 10), 100m), Point(new DateOnly(2026, 4, 28), 150m),
                    Point(new DateOnly(2026, 5, 20), 200m), Point(new DateOnly(2026, 6, 14), 250m)
                ]
            },
            new AccountBalanceHistory
            {
                AccountId = Other.Id, Points = [Point(new DateOnly(2026, 6, 14), 9m)]
            }
        }.ToAsyncEnumerable());
    }

    [Test]
    public async Task OneDayWithoutABalance_HasTheLastBeforeIt()
    {
        // Act
        JsonElement history = await CallAsync("get_balance_history",
            new { from = "2026-05-03", to = "2026-05-03", accountIds = new[] { Current.Id } });

        // Assert
        await Assert.That(Balances(history)).IsEqualTo("2026-04-28 150");
    }

    [Test]
    public async Task UpTo31Days_GivesEveryDayThereIs()
    {
        // Act
        JsonElement history = await CallAsync("get_balance_history",
            new { from = "2026-04-10", to = "2026-04-30", banks = new[] { "Example Bank" } });

        // Assert
        await Assert.That(Balances(history)).IsEqualTo("2026-04-28 150,2026-04-10 100");
    }

    [Test]
    public async Task Longer_GivesMonthEnds()
    {
        // Act
        JsonElement history =
            await CallAsync("get_balance_history", new { accountIds = new[] { Current.Id } });

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(Balances(history)).IsEqualTo("2026-06-14 250,2026-05-20 200,2026-04-28 150");
            await Assert.That(history.GetProperty("period").GetString()).IsEqualTo("2025-06-15 to 2026-06-15");
        }
    }

    [Test]
    public async Task AllAccounts_SaysEachOnesBank()
    {
        // Act
        JsonElement history = await CallAsync("get_balance_history", new { from = "2026-06-14" });

        // Assert
        await Assert.That(string.Join(",", history.GetProperty("balances").EnumerateArray()
            .Select(static x => x.GetProperty("bank").GetString()))).IsEqualTo("Example Bank,Other Bank");
    }

    [Test]
    public async Task MoreThanFifty_LeavesOutTheOldest()
    {
        // Arrange
        _netWorthService.GetBalanceHistoriesAsync(null, Arg.Any<CancellationToken>()).Returns(_ => new[]
        {
            Daily(Current), Daily(Other)
        }.ToAsyncEnumerable());

        // Act
        JsonElement history = await CallAsync("get_balance_history", new { from = "2026-05-16", to = "2026-06-15" });

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(history.GetProperty("balances").GetArrayLength()).IsEqualTo(50);

            await Assert.That(history.GetProperty("balances")[0].GetProperty("date").GetString())
                .IsEqualTo("2026-06-15");

            await Assert.That(history.GetProperty("moreThanShown").GetBoolean()).IsTrue();
        }
    }

    [Test]
    public async Task BeforeTheHistory_SaysThereIsNone()
    {
        // Act
        JsonElement history = await CallAsync("get_balance_history", new { from = "2025-01-01", to = "2025-01-02" });

        // Assert
        await Assert.That(history.GetProperty("note").GetString()).Contains("no balances");
    }

    [Test]
    public async Task DatesBackwards_AreRefused()
    {
        // Act
        JsonElement refusal = await CallAsync("get_balance_history", new { from = "2026-06-02", to = "2026-06-01" });

        // Assert
        await Assert.That(refusal.GetProperty("problem").GetString()).Contains("before the first");
    }

    private static AccountBalanceHistory Daily(AccountInfo account) => new()
    {
        AccountId = account.Id,
        Points = Enumerable.Range(0, 31).Select(static x => Point(new DateOnly(2026, 5, 16).AddDays(x), x)).ToList()
    };

    private static BalancePoint Point(DateOnly date, decimal amount) => new() { Date = date, Amount = amount };

    private static string Balances(JsonElement history) => string.Join(",", history.GetProperty("balances")
        .EnumerateArray()
        .Select(static x => $"{x.GetProperty("date").GetString()} {x.GetProperty("balance").GetDecimal():0}"));
}
