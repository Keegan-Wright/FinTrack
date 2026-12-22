#if DEBUG
using FinanceTracker.Tests.Integration.Http;
using Microsoft.Playwright;

namespace FinanceTracker.Tests.Integration.Ui;

/// <summary>
/// The Debug page's checks that need the whole app, the error bar its critical log brings up, the overlay, test
/// notifications, bank access states and loading the AI module. Debug builds only, as the page is.
/// </summary>
[ParallelLimiter<UiParallelLimit>]
public class DebugToolsTests : UiTestBase
{
    [Test]
    public async Task ShowErrorBar_BringsUpTheBarWhichDismisses()
    {
        // Arrange
        IPage page = await OpenDebugPageAsync();
        ILocator bar = page.Locator("#blazor-error-ui");

        // Act
        await Button(page, "Show the error bar").ClickAsync();

        // Assert
        await Assertions.Expect(bar).ToBeVisibleAsync();
        await Button(page, "Dismiss").ClickAsync();
        await Assertions.Expect(bar).ToBeHiddenAsync();
    }

    [Test]
    public async Task ShowOverlay_CoversThePageThenGoes()
    {
        // Arrange
        IPage page = await OpenDebugPageAsync();
        ILocator overlay = page.GetByText("Checking the overlay");

        // Act
        await Button(page, "Show the overlay").ClickAsync();

        // Assert
        await Assertions.Expect(overlay).ToBeVisibleAsync();

        await Assertions.Expect(overlay).ToBeHiddenAsync(new LocatorAssertionsToBeHiddenOptions
        {
            Timeout = 15_000
        });
    }

    [Test]
    public async Task TestNotification_SentThenRemoved_ShowsUnderTheBellThenGoes()
    {
        // Arrange
        IPage page = await OpenDebugPageAsync();
        ILocator sent = page.GetByText("1 test notification sent");

        // Act
        await Button(page, "Send one").ClickAsync();
        await Assertions.Expect(sent).ToBeVisibleAsync();
        await GoToAsync(page, "/Notifications");

        // Assert
        await Assertions.Expect(page.GetByText("Test consent ending soon notification")).ToBeVisibleAsync();

        // Act, removed again
        await GoToAsync(page, "/Debug");
        await WaitUntilInteractiveAsync(page);
        await Button(page, "Remove test notifications").ClickAsync();

        // Assert
        await Assertions.Expect(page.GetByText("1 test notification removed")).ToBeVisibleAsync();
    }

    [Test]
    public async Task BankAccess_EndedThenPutBack_ShowsTheRenewBannerThenNot()
    {
        // Arrange, consent well within its 90 days
        SignedInUser user = await RegisterSeededUserAsync();
        IPage page = await OpenAsync(ScreenSize.Desktop, user);
        await GoToAsync(page, "/Debug");
        await WaitUntilInteractiveAsync(page);
        ILocator banner = page.Locator(".ft-renew-banner");
        ILocator row = page.Locator(".consent-states__row");
        await Assertions.Expect(row).ToContainTextAsync("Access until");

        // Act
        await row.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Ended" }).ClickAsync();

        // Assert
        await Assertions.Expect(row).ToContainTextAsync("real dates kept");
        await Assertions.Expect(banner).ToContainTextAsync("A bank connection needs renewing to keep syncing.");

        // Act, the real dates back
        await row.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Put back" }).ClickAsync();

        // Assert
        await Assertions.Expect(row).ToContainTextAsync("Access until");
        await Assertions.Expect(banner).ToBeHiddenAsync();
    }

#if FINTRACK_AI
    [Test]
    [Category("AiModule")]
    public async Task LoadAiModule_SaysItLoaded()
    {
        // Arrange
        IPage page = await OpenDebugPageAsync();

        // Act
        await Button(page, "Load the AI module").ClickAsync();

        // Assert
        await Assertions.Expect(page.Locator(".app-diagnostics dd").Last).ToHaveTextAsync("Loaded");
    }
#endif

    private async Task<IPage> OpenDebugPageAsync()
    {
        SignedInUser user = await RegisterUserAsync();
        IPage page = await OpenAsync(ScreenSize.Desktop, user);
        await GoToAsync(page, "/Debug");
        await WaitUntilInteractiveAsync(page);

        return page;
    }
}
#endif
