using System.Text.Json;
using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.Classifications;
using FinanceTracker.Contracts.Services;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Ai;

public class BudgetToolsTests : AiToolTestBase
{
    [Test]
    public async Task GetBudgets_SaysWhatEachCovers()
    {
        // Arrange, one tag since deleted
        Guid budgetId = Guid.NewGuid();
        Guid tag = Guid.NewGuid();
        IBudgetsService budgets = Substitute.For<IBudgetsService>();

        budgets.GetMonthAsync(2026, 5, Arg.Any<CancellationToken>()).Returns(new BudgetMonthOverview
        {
            Month = new DateOnly(2026, 5, 1),
            Budgets =
            [
                new BudgetStatus
                {
                    BudgetId = budgetId,
                    Name = "Food",
                    Limit = 300m,
                    CarriedIn = 20m,
                    Available = 320m,
                    Spent = 120m,
                    Pending = 5m
                }
            ]
        });

        budgets.GetBudgetsAsync(Arg.Any<CancellationToken>()).Returns(new[]
        {
            new Budget
            {
                Id = budgetId,
                Name = "Food",
                TagIds = [tag, Guid.NewGuid()],
                AccountNames = { [Guid.NewGuid()] = "Current" },
                RolloverMode = RolloverMode.CarryUnderspend
            }
        }.ToAsyncEnumerable());

        IClassificationService tags = Substitute.For<IClassificationService>();

        tags.GetAllCustomClassificationsAsync(Arg.Any<CancellationToken>())
            .Returns(new[] { new Classification { ClassificationId = tag, Tag = "Groceries" } }.ToAsyncEnumerable());

        Services.AddSingleton(budgets);
        Services.AddSingleton(tags);

        // Act
        JsonElement budget =
            (await CallAsync("get_budgets", new { year = 2026, month = 5 })).GetProperty("budgets")[0];

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(budget.GetProperty("limit").GetDecimal()).IsEqualTo(300m);
            await Assert.That(budget.GetProperty("carriedIn").GetDecimal()).IsEqualTo(20m);
            await Assert.That(budget.GetProperty("rollover").GetString()).IsEqualTo("CarryUnderspend");
            await Assert.That(budget.GetProperty("tags").EnumerateArray().Single().GetString()).IsEqualTo("Groceries");
            await Assert.That(budget.GetProperty("onAccounts")[0].GetString()).IsEqualTo("Current");
        }
    }

    [Test]
    public async Task GetOneOffBudgets_GivesThePaceWhileRunning_AndWhatToSaveBeforeItStarts()
    {
        // Arrange
        Guid runningId = Guid.NewGuid();
        Guid tag = Guid.NewGuid();
        DateOnly startsOn = new(2026, 6, 1);
        IBudgetsService budgets = Substitute.For<IBudgetsService>();

        budgets.GetOneOffStatusesAsync(Arg.Any<CancellationToken>()).Returns(
        [
            new OneOffBudgetStatus
            {
                BudgetId = runningId, Name = "Trip to Spain", State = OneOffBudgetState.Running, StartsOn = startsOn,
                EndsOn = startsOn.AddDays(13), Total = 1500m, Spent = 900m, Remaining = 600m, ExpectedByNow = 700m,
                OnPaceFor = 1800m, GoingOver = true
            },
            new OneOffBudgetStatus
            {
                BudgetId = Guid.NewGuid(), Name = "Garden", State = OneOffBudgetState.Upcoming,
                StartsOn = startsOn.AddMonths(3), EndsOn = startsOn.AddMonths(4), Total = 600m, Remaining = 600m,
                SavingsGoalId = Guid.NewGuid(), SavingsGoalName = "Garden fund", Saved = 150m, SetAsidePerMonth = 150m
            }
        ]);

        budgets.GetOneOffBudgetsAsync(Arg.Any<CancellationToken>()).Returns(new[]
        {
            new Budget
            {
                Id = runningId, Name = "Trip to Spain", TagIds = [tag],
                OneOff = new OneOffBudget { StartsOn = startsOn, Total = 1500m, KeepsOutOfMonthly = true }
            }
        }.ToAsyncEnumerable());

        IClassificationService tags = Substitute.For<IClassificationService>();

        tags.GetAllCustomClassificationsAsync(Arg.Any<CancellationToken>())
            .Returns(new[] { new Classification { ClassificationId = tag, Tag = "Holiday" } }.ToAsyncEnumerable());

        Services.AddSingleton(budgets);
        Services.AddSingleton(tags);

        // Act
        JsonElement result = await CallAsync("get_one_off_budgets", new { });

        // Assert
        JsonElement running = result.GetProperty("budgets")[0];
        JsonElement upcoming = result.GetProperty("budgets")[1];

        using (Assert.Multiple())
        {
            await Assert.That(result.GetProperty("link").GetString()).IsEqualTo("/Budgets");
            await Assert.That(running.GetProperty("state").GetString()).IsEqualTo("Running");
            await Assert.That(running.GetProperty("onPaceFor").GetDecimal()).IsEqualTo(1800m);
            await Assert.That(running.GetProperty("keptOutOfMonthlyBudgets").GetBoolean()).IsTrue();
            await Assert.That(running.GetProperty("tags")[0].GetString()).IsEqualTo("Holiday");
            await Assert.That(upcoming.GetProperty("savingsGoal").GetString()).IsEqualTo("Garden fund");
            await Assert.That(upcoming.GetProperty("saveEachMonth").GetDecimal()).IsEqualTo(150m);
            await Assert.That(upcoming.TryGetProperty("onPaceFor", out _)).IsFalse();
        }
    }
}
