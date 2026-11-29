#if FINTRACK_AI
using FinanceTracker.Ai.Contracts;
using FinanceTracker.Client.Ai;
using FinanceTracker.Tests.Integration.Ai;
using FinanceTracker.Tests.Integration.Http;
using Microsoft.Playwright;
using System.Net;

namespace FinanceTracker.Tests.Integration.Ui;

/// <summary>
/// Admins choosing which models people may use, and people choosing among them. Which are allowed is shared by the
/// whole install, so these run one at a time.
/// </summary>
[Category("AiModule")]
[NotInParallel(nameof(AiModelTests))]
[ParallelLimiter<UiParallelLimit>]
public class AiModelTests : UiTestBase
{
    [Test]
    [MethodDataSource(typeof(ScreenSize), nameof(ScreenSize.All))]
    public async Task SettingsPage_AdminTicksAModel_PeopleCanUseIt(ScreenSize screen)
    {
        // Arrange
        await AllowAsync(null);
        SignedInUser user = await RegisterUserAsync();
        IPage page = await OpenAsync(screen, App.FirstUser);
        await GoToAsync(page, "/Ai/Settings");
        await WaitUntilInteractiveAsync(page);

        // Act
        await page.GetByLabel($"Allow {FakeOllama.BigModel}").ClickAsync();
        await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Save" }).ClickAsync();
        await Assertions.Expect(page.GetByText("Models saved")).ToBeVisibleAsync();

        // Assert
        AiModels models = await Models(user).GetModelsAsync(CancellationToken);
        using (Assert.Multiple())
        {
            await Assert.That(models.Models.Select(static x => x.Name)).IsEquivalentTo([FakeOllama.BigModel]);
            await Assert.That(models.Current).IsEqualTo(FakeOllama.BigModel);
            await Assert.That(await page.GetByLabel($"Allow {FakeOllama.ModelWithoutTools}").IsDisabledAsync())
                .IsTrue();
            await Assert.That(await WhatScrollsSidewaysAsync(page)).IsEmpty();
            await Assert.That(BrowserErrors).IsEmpty();
        }
    }

    [Test]
    public async Task SettingsPage_IsInTheMenuForAdminsOnly()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        IPage adminPage = await OpenAsync(ScreenSize.Desktop, App.FirstUser);
        IPage userPage = await OpenAsync(ScreenSize.Desktop, user);

        // Act
        await GoToAsync(adminPage, "/");
        await WaitUntilInteractiveAsync(adminPage);
        await GoToAsync(userPage, "/");
        await WaitUntilInteractiveAsync(userPage);

        // Assert
        await Assertions.Expect(adminPage.Locator("#nav-drawer a[href='Ai/Settings']")).ToBeVisibleAsync();
        await Assertions.Expect(userPage.Locator("#nav-drawer a[href='Ai/Settings']")).ToHaveCountAsync(0);
    }

    [Test]
    [MethodDataSource(typeof(ScreenSize), nameof(ScreenSize.All))]
    public async Task Profile_ChoosingAModel_KeepsIt(ScreenSize screen)
    {
        // Arrange
        await AllowAsync(FakeOllama.BigModel, FakeOllama.SmallModel, FakeOllama.BigModel);
        SignedInUser user = await RegisterUserAsync();
        await new AiApiClient(ApiFor(user).Get<IHttpClientFactory>())
            .ChangeOptInAsync(new ChangeAiOptIn { OptedIn = true }, CancellationToken);
        IPage page = await OpenAsync(screen, user);
        await GoToAsync(page, "/YourProfile");
        await WaitUntilInteractiveAsync(page);

        // Act
        await page.GetByLabel("Answers come from").ClickAsync();
        await page.Locator(".mud-popover-open .mud-list-item")
            .GetByText(FakeOllama.SmallModel, new LocatorGetByTextOptions { Exact = true })
            .ClickAsync();
        await Assertions.Expect(page.GetByText("Model changed")).ToBeVisibleAsync();

        // Assert
        AiModels models = await Models(user).GetModelsAsync(CancellationToken);
        using (Assert.Multiple())
        {
            await Assert.That(models.Chosen).IsEqualTo(FakeOllama.SmallModel);
            await Assert.That(await WhatScrollsSidewaysAsync(page)).IsEmpty();
            await Assert.That(BrowserErrors).IsEmpty();
        }
    }

    [Test]
    public async Task SaveSettings_NotAnAdmin_IsRefused()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();

        // Act
        HttpStatusCode? status = await SaveStatusAsync(user, FakeOllama.BigModel, FakeOllama.BigModel);

        // Assert
        await Assert.That(status).IsEqualTo(HttpStatusCode.Forbidden);
    }

    [Test]
    [Arguments(null, FakeOllama.BigModel, HttpStatusCode.BadRequest)]
    [Arguments(FakeOllama.SmallModel, FakeOllama.BigModel, HttpStatusCode.BadRequest)]
    [Arguments(FakeOllama.ModelWithoutTools, FakeOllama.ModelWithoutTools, HttpStatusCode.NotFound)]
    public async Task SaveSettings_ThatDontMakeSense_AreRefused(string? defaultModel, string allowed,
        HttpStatusCode expected)
    {
        // Act
        HttpStatusCode? status = await SaveStatusAsync(App.FirstUser, defaultModel, allowed);

        // Assert
        await Assert.That(status).IsEqualTo(expected);
    }

    [Test]
    public async Task ChangeModel_NotAllowed_IsRefused()
    {
        // Arrange
        await AllowAsync(FakeOllama.BigModel, FakeOllama.BigModel);
        SignedInUser user = await RegisterUserAsync();

        // Act
        HttpRequestException? refused = await Assert.That(async () => await Models(user)
                .ChangeModelAsync(new ChangeAiModel { Name = FakeOllama.SmallModel }, CancellationToken))
            .Throws<HttpRequestException>();

        // Assert
        await Assert.That(refused?.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    private Task<AiModelSettings> AllowAsync(string? defaultModel, params string[] allowed) =>
        Settings(App.FirstUser).SaveSettingsAsync(
            new SaveAiModelSettings { Allowed = allowed, Default = defaultModel }, CancellationToken);

    /// <summary>
    /// What saving as <paramref name="user"/> answers, null when it's saved.
    /// </summary>
    private async Task<HttpStatusCode?> SaveStatusAsync(SignedInUser user, string? defaultModel, string allowed)
    {
        try
        {
            await Settings(user).SaveSettingsAsync(
                new SaveAiModelSettings { Allowed = [allowed], Default = defaultModel }, CancellationToken);
            return null;
        }
        catch (HttpRequestException ex)
        {
            return ex.StatusCode;
        }
    }

    private AiModelApiClient Models(SignedInUser user) => new(ApiFor(user).Get<IHttpClientFactory>());

    private AiModelSettingsApiClient Settings(SignedInUser user) => new(ApiFor(user).Get<IHttpClientFactory>());
}
#endif
