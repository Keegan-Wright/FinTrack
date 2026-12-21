using System.Text.Json;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Contracts.SavingsGoals;
using FinanceTracker.Contracts.Services;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Ai;

public class SavingsGoalToolsTests : AiToolTestBase
{
    private static readonly SavingsGoal Holiday = new()
    {
        Id = Guid.NewGuid(), Name = "Holiday fund", Source = SavingsGoalSource.Account, AccountName = "Savings"
    };

    private readonly ISavingsGoalsService _savingsGoalsService = Substitute.For<ISavingsGoalsService>();

    public SavingsGoalToolsTests()
    {
        Services.AddSingleton(_savingsGoalsService);

        _savingsGoalsService.GetSavingsGoalsAsync(Arg.Any<CancellationToken>())
            .Returns(_ => new[] { Holiday }.ToAsyncEnumerable());
    }

    [Test]
    public async Task Named_HasWhatWasSavedAtMonthEnds()
    {
        // Arrange
        HasHistory(Point(new DateOnly(2026, 4, 1), 100m), Point(new DateOnly(2026, 4, 30), 150m),
            Point(new DateOnly(2026, 5, 2), 200m));

        // Act
        JsonElement goals = await CallAsync("get_savings_goals", new { name = "holiday" });

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(string.Join(",", goals.GetProperty("history").EnumerateArray()
                .Select(static x => x.GetProperty("date").GetString()))).IsEqualTo("2026-04-30,2026-05-02");

            await Assert.That(goals.GetProperty("goals")[0].GetProperty("trackedBy").GetString()).IsEqualTo("Account");
            await Assert.That(goals.GetProperty("goals")[0].GetProperty("account").GetString()).IsEqualTo("Savings");
        }
    }

    [Test]
    public async Task Named_WithoutAnyHistory_SaysSo()
    {
        // Arrange
        HasHistory();

        // Act
        JsonElement goals = await CallAsync("get_savings_goals", new { name = "Holiday fund" });

        // Assert
        await Assert.That(goals.GetProperty("note").GetString()).Contains("no history");
    }

    [Test]
    public async Task UnknownName_IsRefusedWithTheNames()
    {
        // Act
        JsonElement refusal = await CallAsync("get_savings_goals", new { name = "Boat" });

        // Assert
        await Assert.That(refusal.GetProperty("names")[0].GetString()).IsEqualTo("Holiday fund");
    }

    private void HasHistory(params BalancePoint[] points) =>
        _savingsGoalsService.GetSavingsGoalHistoryAsync(Holiday.Id, Arg.Any<CancellationToken>())
            .Returns(points.ToList());

    private static BalancePoint Point(DateOnly date, decimal amount) => new() { Date = date, Amount = amount };
}
