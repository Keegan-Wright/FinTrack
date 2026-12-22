using FinanceTracker.Tests.Integration.Http;
using Microsoft.Playwright;

namespace FinanceTracker.Tests.Integration.Ui;

/// <summary>
/// Arranging the dashboard, with the arrows and switches at every width and by dragging on desktop, kept for the
/// next visit.
/// </summary>
[ParallelLimiter<UiParallelLimit>]
public class DashboardLayoutFlowTests : UiTestBase
{
    [Test]
    [MethodDataSource(typeof(ScreenSize), nameof(ScreenSize.All))]
    public async Task ArrowsAndSwitches_ChangeTheDashboard_AndAreKept(ScreenSize screen)
    {
        // Arrange
        SignedInUser user = await RegisterSeededUserAsync();
        IPage page = await OpenAsync(screen, user);
        await GoToAsync(page, "/");
        await WaitUntilLoadedAsync(page);

        // Act, net worth off and savings goals moved up above budgets
        await Button(page, "Edit dashboard").ClickAsync();
        await page.GetByLabel("Show Net worth", new PageGetByLabelOptions { Exact = true }).UncheckAsync();
        await Button(page, "Move Savings goals up").ClickAsync();
        await Button(page, "Save").ClickAsync();
        await WaitUntilLoadedAsync(page);
        List<string> saved = await CardTitlesAsync(page);
        await page.ReloadAsync();
        await WaitUntilInteractiveAsync(page);
        await WaitUntilLoadedAsync(page);
        List<string> reloaded = await CardTitlesAsync(page);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(saved).DoesNotContain("Net worth");
            await Assert.That(saved.IndexOf("Savings goals")).IsLessThan(saved.IndexOf("Budgets"));
            await Assert.That(reloaded).IsEquivalentTo(saved, TUnit.Assertions.Enums.CollectionOrdering.Matching);
            await Assert.That(BrowserErrors).IsEmpty();
        }
    }

    [Test]
    public async Task Drag_OnDesktop_MovesTheCard()
    {
        // Arrange
        SignedInUser user = await RegisterSeededUserAsync();
        IPage page = await OpenAsync(ScreenSize.Desktop, user);
        await GoToAsync(page, "/");
        await WaitUntilLoadedAsync(page);
        await Button(page, "Edit dashboard").ClickAsync();

        // Act, budgets dragged by its handle onto the first card
        ILocator budgets = EditorCard(page, "Budgets").Locator(".ft-dashboard-editor__handle");
        await budgets.DragToAsync(EditorCard(page, "Summary"));
        await Button(page, "Save").ClickAsync();
        await WaitUntilLoadedAsync(page);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That((await CardTitlesAsync(page))[0]).IsEqualTo("Budgets");
            await Assert.That(BrowserErrors).IsEmpty();
        }
    }

    [Test]
    [MethodDataSource(typeof(ScreenSize), nameof(ScreenSize.All))]
    public async Task Editor_HasNoAccessibilityProblems(ScreenSize screen)
    {
        // Arrange
        SignedInUser user = await RegisterSeededUserAsync();
        IPage page = await OpenAsync(screen, user);
        await GoToAsync(page, "/");
        await WaitUntilLoadedAsync(page);

        // Act
        await Button(page, "Edit dashboard").ClickAsync();
        await EditorCard(page, "Budgets").WaitForAsync();

        // Assert
        await Assert.That(await AccessibilityProblemsAsync(page)).IsEmpty();
    }

    /// <summary>
    /// The editor's row for the card titled <paramref name="title"/>.
    /// </summary>
    private static ILocator EditorCard(IPage page, string title) =>
        page.Locator(".ft-dashboard-editor__card").Filter(new LocatorFilterOptions
        {
            Has = page.GetByText(title, new PageGetByTextOptions { Exact = true })
        });

    /// <summary>
    /// Each dashboard card's title, first to last.
    /// </summary>
    private static async Task<List<string>> CardTitlesAsync(IPage page)
    {
        IReadOnlyList<string> titles = await page.Locator(".ft-section__heading > .mud-typography-subtitle1")
            .AllInnerTextsAsync();

        return titles.Select(static x => x.Trim()).ToList();
    }
}
