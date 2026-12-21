using System.Text.Json;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Contracts.Services;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using TUnit.Assertions.Enums;

namespace FinanceTracker.Tests.Unit.Ai;

public class NetWorthToolsTests : AiToolTestBase
{
    private readonly INetWorthService _netWorthService = Substitute.For<INetWorthService>();

    public NetWorthToolsTests()
    {
        Services.AddSingleton(_netWorthService);
    }

    [Test]
    public async Task GetNetWorth_KeepsTheLastPointOfEachMonth()
    {
        // Arrange
        Returns([
            Point(new DateOnly(2026, 4, 30), 1000m),
            Point(new DateOnly(2026, 5, 1), 1100m),
            Point(new DateOnly(2026, 5, 31), 1200m),
            Point(new DateOnly(2026, 6, 14), 1300m)
        ]);

        // Act
        JsonElement netWorth = await CallAsync("get_net_worth");

        // Assert
        List<decimal> months = netWorth.GetProperty("months").EnumerateArray()
            .Select(x => x.GetProperty("netWorth").GetDecimal())
            .ToList();

        await Assert.That(months).IsEquivalentTo([1000m, 1200m, 1300m], CollectionOrdering.Matching);
        await Assert.That(netWorth.GetProperty("now").GetProperty("netWorth").GetDecimal()).IsEqualTo(1300m);
    }

    [Test]
    public async Task GetNetWorth_AccountsInOtherCurrencies_ListsThemAsNotCounted()
    {
        // Arrange
        _netWorthService.GetNetWorthAsync(Arg.Any<DateOnly?>(), Arg.Any<CancellationToken>())
            .Returns(new NetWorthHistory
            {
                Points = [Point(new DateOnly(2026, 6, 14), 1300m)],
                InOtherCurrencies =
                [
                    new NetWorthItem
                    {
                        Name = "Euros", Kind = NetWorthItemKind.Account, Amount = 300m, Currency = "EUR"
                    }
                ]
            });

        // Act
        JsonElement netWorth = await CallAsync("get_net_worth");

        // Assert
        JsonElement notCounted = netWorth.GetProperty("notCounted").EnumerateArray().Single();

        using (Assert.Multiple())
        {
            await Assert.That(notCounted.GetProperty("name").GetString()).IsEqualTo("Euros");
            await Assert.That(notCounted.GetProperty("amount").GetDecimal()).IsEqualTo(300m);
            await Assert.That(notCounted.GetProperty("currency").GetString()).IsEqualTo("EUR");
            await Assert.That(netWorth.GetProperty("parts").GetArrayLength()).IsEqualTo(0);
        }
    }

    [Test]
    public async Task GetNetWorth_KeepsTheLastTwoYearsOfMonths()
    {
        // Arrange
        DateOnly start = new(2023, 1, 31);
        Returns(Enumerable.Range(0, 30).Select(x => Point(start.AddMonths(x), x)).ToList());

        // Act
        JsonElement netWorth = await CallAsync("get_net_worth");

        // Assert
        await Assert.That(netWorth.GetProperty("months").GetArrayLength()).IsEqualTo(24);
    }

    [Test]
    public async Task GetNetWorth_WithoutHistory_HasNoCurrentValue()
    {
        // Arrange
        Returns([]);

        // Act
        JsonElement netWorth = await CallAsync("get_net_worth");

        // Assert, nulls are left out of tool results
        await Assert.That(netWorth.TryGetProperty("now", out _)).IsFalse();
    }

    [Test]
    public async Task GetNetWorth_NothingBeforeThisYear_GivesTheChangeSinceTheHistoryStarts()
    {
        // Arrange
        Returns([Point(new DateOnly(2026, 3, 4), 1000m), Point(new DateOnly(2026, 6, 14), 1366.84m)]);

        // Act
        JsonElement netWorth = await CallAsync("get_net_worth");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(netWorth.TryGetProperty("changeThisYear", out _)).IsFalse();
            await Assert.That(netWorth.GetProperty("historyStarts").GetString()).IsEqualTo("2026-03-04");
            await Assert.That(netWorth.GetProperty("changeSinceHistoryStarts").GetDecimal()).IsEqualTo(366.84m);
            await Assert.That(netWorth.GetProperty("note").GetString()).Contains("no history from before this year");
        }
    }

    [Test]
    public async Task GetNetWorth_ChangeThisYearKnown_HasNoNote()
    {
        // Arrange
        Returns([Point(new DateOnly(2025, 12, 1), 1000m), Point(new DateOnly(2026, 6, 14), 1300m)],
            changeThisYear: 300m);

        // Act
        JsonElement netWorth = await CallAsync("get_net_worth");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(netWorth.GetProperty("changeThisYear").GetDecimal()).IsEqualTo(300m);
            await Assert.That(netWorth.TryGetProperty("note", out _)).IsFalse();
        }
    }

    [Test]
    public async Task GetNetWorth_OneDay_SaysThereIsNoChangeYet()
    {
        // Arrange
        Returns([Point(new DateOnly(2026, 6, 14), 1300m)]);

        // Act
        JsonElement netWorth = await CallAsync("get_net_worth");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(netWorth.TryGetProperty("changeSinceHistoryStarts", out _)).IsFalse();
            await Assert.That(netWorth.GetProperty("note").GetString()).Contains("only just started");
        }
    }

    [Test]
    public async Task GetNetWorth_From_CutsTheMonthsButNotWhereTheHistoryStarts()
    {
        // Arrange
        Returns([
            Point(new DateOnly(2026, 3, 4), 1000m), Point(new DateOnly(2026, 5, 31), 1200m),
            Point(new DateOnly(2026, 6, 14), 1300m)
        ]);

        // Act
        JsonElement netWorth = await CallAsync("get_net_worth", new { from = "2026-06-01" });

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(netWorth.GetProperty("months").GetArrayLength()).IsEqualTo(1);
            await Assert.That(netWorth.GetProperty("historyStarts").GetString()).IsEqualTo("2026-03-04");
            await Assert.That(netWorth.GetProperty("changeSinceHistoryStarts").GetDecimal()).IsEqualTo(300m);
        }
    }

    /// <summary>
    /// The service's history, cut to the days asked for as it does.
    /// </summary>
    private void Returns(List<NetWorthPoint> points, decimal? changeThisYear = null) =>
        _netWorthService.GetNetWorthAsync(Arg.Any<DateOnly?>(), Arg.Any<CancellationToken>())
            .Returns(call => new NetWorthHistory
            {
                Points = points.Where(x => call.Arg<DateOnly?>() is not { } from || x.Date >= from).ToList(),
                ChangeThisYear = changeThisYear,
                Breakdown = []
            });

    private static NetWorthPoint Point(DateOnly date, decimal netWorth) =>
        new() { Date = date, Assets = netWorth, Liabilities = 0, NetWorth = netWorth };
}
