using FinanceTracker.Contracts.SavedViews;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Tests.Integration.Http;
using Microsoft.Playwright;

namespace FinanceTracker.Tests.Integration.Ui;

/// <summary>
/// Search from the app bar, by mouse and touch at every width and by keyboard alone on desktop.
/// </summary>
[ParallelLimiter<UiParallelLimit>]
public class SearchFlowTests : UiTestBase
{
    [Test]
    [MethodDataSource(typeof(ScreenSize), nameof(ScreenSize.All))]
    public async Task SearchButton_FindsABudget_AndOpensItsPage(ScreenSize screen)
    {
        // Arrange
        SignedInUser user = await RegisterSeededUserAsync();
        IPage page = await OpenAsync(screen, user);
        await GoToAsync(page, "/");
        await WaitUntilLoadedAsync(page);

        // Act
        await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Search" })
            .Locator("visible=true").ClickAsync();

        await Assertions.Expect(SearchBox(page)).ToBeFocusedAsync();
        await SearchBox(page).FillAsync(SeededUser.Budget);
        await Result(page, SeededUser.Budget).ClickAsync();
        await page.WaitForURLAsync("**/Budgets");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(new Uri(page.Url).AbsolutePath).IsEqualTo("/Budgets");
            await Assert.That(BrowserErrors).IsEmpty();
        }
    }

    [Test]
    public async Task CtrlK_KeyboardAlone_OpensTheTransactionsPageSearched_AndRemembersIt()
    {
        // Arrange
        SignedInUser user = await RegisterSeededUserAsync();
        IPage page = await OpenAsync(ScreenSize.Desktop, user);
        await GoToAsync(page, "/");
        await WaitUntilLoadedAsync(page);

        // Act
        await page.Keyboard.PressAsync("Control+k");
        await Assertions.Expect(SearchBox(page)).ToBeFocusedAsync();
        await page.Keyboard.TypeAsync("corner");
        await Result(page, "Search transactions for \"corner\"").Or(SeeAll(page)).WaitForAsync();

        while (!await SeeAllChosenAsync(page))
        {
            await page.Keyboard.PressAsync("ArrowDown");
        }

        await page.Keyboard.PressAsync("Enter");
        await page.WaitForURLAsync("**/Transactions#text=corner");
        await WaitUntilLoadedAsync(page);
        await page.Keyboard.PressAsync("Control+k");

        // Assert
        using (Assert.Multiple())
        {
            await Assertions.Expect(page.GetByText(SeededUser.Groceries).First).ToBeVisibleAsync();
            await Assertions.Expect(Result(page, "corner")).ToBeVisibleAsync();
            await Assert.That(BrowserErrors).IsEmpty();
        }
    }

    [Test]
    public async Task SeeAll_FromTheTransactionsPage_ShowsThoseMatching()
    {
        // Arrange, on Transactions already, where following the link only changes the part after the #
        SignedInUser user = await RegisterSeededUserAsync();
        IPage page = await OpenAsync(ScreenSize.Desktop, user);
        await GoToAsync(page, "/Transactions");
        await WaitUntilLoadedAsync(page);
        await Assertions.Expect(page.GetByText(SeededUser.Pay).First).ToBeVisibleAsync();

        // Act
        await page.Keyboard.PressAsync("Control+k");
        await page.Keyboard.TypeAsync("corner");
        await SeeAll(page).Or(Result(page, "Search transactions for \"corner\"")).ClickAsync();
        await WaitUntilLoadedAsync(page);

        // Assert
        using (Assert.Multiple())
        {
            await Assertions.Expect(page.GetByPlaceholder("Search descriptions and notes")).ToHaveValueAsync("corner");
            await Assertions.Expect(page.GetByText(SeededUser.Groceries).First).ToBeVisibleAsync();
            await Assertions.Expect(page.GetByText(SeededUser.Pay)).ToHaveCountAsync(0);
            await Assert.That(BrowserErrors).IsEmpty();
        }
    }

    [Test]
    public async Task Rule_FoundByName_OpensItsEditor()
    {
        // Arrange
        SignedInUser user = await RegisterSeededUserAsync();
        IPage page = await OpenAsync(ScreenSize.Desktop, user);
        await GoToAsync(page, "/");
        await WaitUntilLoadedAsync(page);

        // Act
        await page.Keyboard.PressAsync("Control+k");
        await page.Keyboard.TypeAsync(SeededUser.Rule);
        await Result(page, SeededUser.Rule).ClickAsync();
        await page.WaitForURLAsync("**/Rules/*");

        // Assert
        using (Assert.Multiple())
        {
            await Assertions.Expect(page.GetByLabel("Name", new PageGetByLabelOptions { Exact = true }))
                .ToHaveValueAsync(SeededUser.Rule);

            await Assert.That(BrowserErrors).IsEmpty();
        }
    }

    [Test]
    public async Task SavedView_FromTheTransactionsPage_OpensIt()
    {
        // Arrange, on Transactions already, with a view of the corner shop
        SignedInUser user = await RegisterSeededUserAsync();

        await ApiFor(user).Get<ISavedViewsService>().AddSavedViewAsync(
            new SaveSavedView { Name = "Shop runs", Link = "#text=corner" }, CancellationToken);

        IPage page = await OpenAsync(ScreenSize.Desktop, user);
        await GoToAsync(page, "/Transactions");
        await WaitUntilLoadedAsync(page);

        // Act
        await page.Keyboard.PressAsync("Control+k");
        await page.Keyboard.TypeAsync("shop runs");
        await Result(page, "Shop runs").ClickAsync();
        await WaitUntilLoadedAsync(page);

        // Assert
        using (Assert.Multiple())
        {
            await Assertions.Expect(Button(page, "Shop runs")).ToBeVisibleAsync();
            await Assertions.Expect(page.GetByText(SeededUser.Groceries).First).ToBeVisibleAsync();
            await Assertions.Expect(page.GetByText(SeededUser.Pay)).ToHaveCountAsync(0);
            await Assert.That(BrowserErrors).IsEmpty();
        }
    }

    [Test]
    [MethodDataSource(typeof(ScreenSize), nameof(ScreenSize.All))]
    public async Task Open_WithResults_HasNoAccessibilityProblems(ScreenSize screen)
    {
        // Arrange
        SignedInUser user = await RegisterSeededUserAsync();
        IPage page = await OpenAsync(screen, user);
        await GoToAsync(page, "/");
        await WaitUntilLoadedAsync(page);

        // Act
        await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Search" })
            .Locator("visible=true").ClickAsync();

        await SearchBox(page).FillAsync("shop");
        await page.GetByRole(AriaRole.Option).Filter(new LocatorFilterOptions { HasText = "\"shop\"" }).WaitForAsync();

        // Assert
        await Assert.That(await AccessibilityProblemsAsync(page)).IsEmpty();
    }

    private static ILocator SearchBox(IPage page) =>
        page.GetByRole(AriaRole.Combobox, new PageGetByRoleOptions { Name = "Search" });

    private static ILocator Result(IPage page, string title) =>
        page.GetByRole(AriaRole.Option).Filter(new LocatorFilterOptions
        {
            Has = page.GetByText(title, new PageGetByTextOptions { Exact = true })
        });

    private static ILocator SeeAll(IPage page) =>
        page.GetByRole(AriaRole.Option).Filter(new LocatorFilterOptions { HasText = "matching \"corner\"" });

    /// <summary>
    /// Whether the row the arrows have chosen is the one searching the transactions page.
    /// </summary>
    private static async Task<bool> SeeAllChosenAsync(IPage page)
    {
        ILocator chosen = page.Locator("[role=option][aria-selected=true]");
        string text = await chosen.InnerTextAsync();

        return text.Contains("\"corner\"", StringComparison.Ordinal);
    }
}
