using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Tests.Integration.Http;
using FinanceTracker.Tests.Unit.Shared.Fakers;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.Playwright;

namespace FinanceTracker.Tests.Integration.Ui;

/// <summary>
/// Covering an overspent budget from another and undoing it, which has to fit and work on a phone as well as a
/// desktop. Groceries is £30 over its £100, and Fun has all its £100 left.
/// </summary>
[ParallelLimiter<UiParallelLimit>]
public class BudgetMoveFlowTests : UiTestBase
{
    [Test]
    [MethodDataSource(typeof(ScreenSize), nameof(ScreenSize.All))]
    public async Task CoverFrom_MovesTheOverspend_ThenUndone(ScreenSize screen)
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        await SeedAsync(user);
        IPage page = await OpenAsync(screen, user);
        await GoToAsync(page, "/Budgets");

        // Act
        await CoverButton(page).ClickAsync();
        ILocator dialog = Dialog(page);
        await Assertions.Expect(dialog).ToBeVisibleAsync();
        await Assertions.Expect(dialog.GetByLabel("Amount")).ToHaveValueAsync("30");
        await dialog.GetByLabel("Note").FillAsync("Food shop ran over");
        List<string> dialogProblems = await AccessibilityProblemsAsync(page);
        List<string> dialogTooWide = await WhatScrollsSidewaysAsync(page);
        await Button(page, "OK").ClickAsync();
        await Assertions.Expect(dialog).ToBeHiddenAsync();
        await Assertions.Expect(page.GetByText("Fun to Groceries")).ToBeVisibleAsync();
        List<string> pageProblems = await AccessibilityProblemsAsync(page);
        List<string> pageTooWide = await WhatScrollsSidewaysAsync(page);
        await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Undo Fun to Groceries" }).ClickAsync();

        await Dialog(page).GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Undo", Exact = true })
            .ClickAsync();

        // Assert
        await Assertions.Expect(page.GetByText("Fun to Groceries")).ToBeHiddenAsync();
        await Assertions.Expect(CoverButton(page)).ToBeVisibleAsync();

        using (Assert.Multiple())
        {
            await Assert.That(dialogProblems).IsEmpty();
            await Assert.That(dialogTooWide).IsEmpty();
            await Assert.That(pageProblems).IsEmpty();
            await Assert.That(pageTooWide).IsEmpty();
            await Assert.That(BrowserErrors).IsEmpty();
        }
    }

    private static ILocator CoverButton(IPage page) =>
        page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Cover from another budget for Groceries" });

    private async Task SeedAsync(SignedInUser user)
    {
        BudgetMonth month = BudgetMonth.Of(TodayFor(user));

        await Scenario.Do(s => s.BankConnectionScenario.WithConnection("bank", user.Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.ClassificationScenario.WithClassification("food", user.Username, "Food shop"))
            .Do(s => s.ClassificationScenario.WithClassification("fun", user.Username, "Going out"))
            .Do(s => s.TransactionScenario.WithTransaction("shop", "main", new TransactionDetailsFaker().Generate() with
            {
                Amount = -130m, Category = "PURCHASE", OccurredAt = NowFor(user).AddMinutes(-5), IsPending = false
            }))
            .Do(s => s.TransactionScenario.WithCustomClassification("shop", "food"))
            .Do(s => s.BudgetScenario.WithBudget("groceries", user.Username, userId => new Budget(userId,
                "Groceries", [Scenario.ClassificationMappings["food"]], [], 100m, month, RolloverMode.None)))
            .Do(s => s.BudgetScenario.WithBudget("fun", user.Username, userId => new Budget(userId, "Fun",
                [Scenario.ClassificationMappings["fun"]], [], 100m, month, RolloverMode.None)));
    }
}
