using FinanceTracker.Domain.NetWorth.Projections;
using FinanceTracker.Infrastructure;
using FinanceTracker.Tests.Integration.Http;
using Microsoft.Playwright;

namespace FinanceTracker.Tests.Integration.Ui;

/// <summary>
/// The dialogs a page opens to add something, on a phone, the smallest screen they have to fit. All of each dialog
/// is on the screen, its buttons included, and axe finds nothing in it. The budget dialog is filled in and saved
/// on each screen in <see cref="BudgetFlowTests"/>.
/// </summary>
[ParallelLimiter<UiParallelLimit>]
public class DialogFitTests : UiTestBase
{
    public static IEnumerable<(string Path, string Button)> AddDialogs() =>
    [
        ("/Bills", "New bill"),
        ("/Debts", "New debt"),
        ("/SavingsGoals", "New goal"),
        ("/Classifications", "New tag"),
        ("/HouseholdMembers", "Add person"),
        ("/Calendar", "Add event")
    ];

    [Test]
    [MethodDataSource(nameof(AddDialogs))]
    public async Task AddDialog_OnAPhone_FitsTheScreenAndIsAccessible(string path, string button)
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        IPage page = await OpenAsync(ScreenSize.Phone, user);
        await GoToAsync(page, path);

        // Act
        await Button(page, button).ClickAsync();
        ILocator dialog = Dialog(page);
        await Assertions.Expect(dialog).ToBeVisibleAsync();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(await FitsOnScreenAsync(page, dialog)).IsTrue();
            await Assert.That(await WhatScrollsSidewaysAsync(page)).IsEmpty();
            await Assert.That(await AccessibilityProblemsAsync(page)).IsEmpty();
            await Assert.That(BrowserErrors).IsEmpty();
        }
    }

    [Test]
    [MethodDataSource(typeof(ScreenSize), nameof(ScreenSize.All))]
    public async Task ProjectionPlans_FilledInAndSaved_FitsAndSaysTheChance(ScreenSize screen)
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();

        await using (FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken))
        {
            ProjectionSettings settings = new(Scenario.UserMappings[user.Username]);
            settings.ChangeAges(DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-30), 60);
            settings.ChangeSaving(500m, addFreedPayments: true);
            context.ProjectionSettings.Add(settings);
            await context.SaveChangesAsync(CancellationToken);
        }

        IPage page = await OpenAsync(screen, user);
        await GoToAsync(page, "/NetWorth/ahead");

        // Act
        await Button(page, "Change your plans").ClickAsync();
        ILocator dialog = Dialog(page);
        await Assertions.Expect(dialog).ToBeVisibleAsync();
        await dialog.GetByLabel("Have a goal").CheckAsync();
        await dialog.GetByLabel("Net worth to have").FillAsync("1000");
        await Button(page, "Add a withdrawal").ClickAsync();
        await dialog.GetByLabel("Name").FillAsync("House deposit");
        await dialog.GetByLabel("Amount", new LocatorGetByLabelOptions { Exact = true }).FillAsync("2000");
        bool fits = await FitsOnScreenAsync(page, dialog);
        List<string> tooWide = await WhatScrollsSidewaysAsync(page);
        List<string> problems = await AccessibilityProblemsAsync(page);
        await Button(page, "OK").ClickAsync();

        // Assert
        await Assertions.Expect(dialog).ToBeHiddenAsync();
        await Assertions.Expect(page.GetByText("More than 9 in 10").First).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByText("House deposit")).ToBeVisibleAsync();

        using (Assert.Multiple())
        {
            await Assert.That(fits).IsTrue();
            await Assert.That(tooWide).IsEmpty();
            await Assert.That(problems).IsEmpty();
            await Assert.That(await WhatScrollsSidewaysAsync(page)).IsEmpty();
            await Assert.That(await AccessibilityProblemsAsync(page)).IsEmpty();
            await Assert.That(BrowserErrors).IsEmpty();
        }
    }
}
