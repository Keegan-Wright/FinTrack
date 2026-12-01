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
}
