using System.Net;
using FinanceTracker.Ai.Contracts;
using FinanceTracker.Ai.Contracts.Chat;
using FinanceTracker.Client.Ai;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Tests.Integration.Ai;
using FinanceTracker.Tests.Integration.Http;
using Microsoft.Playwright;

namespace FinanceTracker.Tests.Integration.Ui;

/// <summary>
/// Asking questions, in the browser and over the API. Alongside <see cref="AiModelTests"/>, as which models are
/// allowed is shared by the whole install.
/// </summary>
[Category("AiModule")]
[NotInParallel(nameof(AiModelTests))]
[ParallelLimiter<UiParallelLimit>]
public class AiChatTests : UiTestBase
{
    [Test]
    [MethodDataSource(typeof(ScreenSize), nameof(ScreenSize.All))]
    public async Task Asking_ShowsTheAnswerWithItsSourcesAndKeepsIt(ScreenSize screen)
    {
        // Arrange
        SignedInUser user = await RegisterWithAiAsync();
        IPage page = await OpenAsync(screen, user);
        await GoToAsync(page, "/Ai");

        // Act
        await AskAsync(page, FakeOllama.DebtsQuestion);

        // Assert
        ILocator answer = page.Locator(".ai-entry__answer");
        await Assertions.Expect(answer).ToContainTextAsync("You owe nothing at all.");
        await Assertions.Expect(answer.Locator("strong")).ToHaveTextAsync("nothing");

        await Assertions.Expect(answer.GetByRole(AriaRole.Link, new LocatorGetByRoleOptions { Name = "Debts" }))
            .ToHaveAttributeAsync("href", "/Debts");

        await Assertions.Expect(answer).ToContainTextAsync($"Ollama, {FakeOllama.BigModel}");
        // Ten read and five written each time it's asked, the tool call then the answer
        await Assertions.Expect(answer).ToContainTextAsync("20 tokens read, 10 written");
        await Assertions.Expect(answer).ToContainTextAsync("Took ");
        await Assertions.Expect(page.GetByText($"Talking to Ollama, {FakeOllama.BigModel}")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".ai-conversations__link")).ToHaveTextAsync(FakeOllama.DebtsQuestion);

        AiConversationSummary saved = (await Conversations(user).GetConversationsAsync(CancellationToken)).Single();

        using (Assert.Multiple())
        {
            await Assert.That(page.Url).Contains($"chat={saved.Id}");
            await Assert.That(await WhatScrollsSidewaysAsync(page)).IsEmpty();
            await Assert.That(BrowserErrors).IsEmpty();
        }
    }

    [Test]
    [MethodDataSource(typeof(ScreenSize), nameof(ScreenSize.All))]
    public async Task Answer_ShowsWhatWasLookedUpAndChecksItsAmounts(ScreenSize screen)
    {
        // Arrange
        SignedInUser user = await RegisterWithAiAsync();
        IPage page = await OpenAsync(screen, user);
        await GoToAsync(page, "/Ai");

        // Act
        await AskAsync(page, FakeOllama.TotalsQuestion);

        // Assert, the same while it's answered and opened again
        for (int i = 0; i < 2; i++)
        {
            ILocator answer = page.Locator(".ai-entry__answer");
            await Assertions.Expect(answer.Locator(".ai-source")).ToContainTextAsync("everything up to 29 Nov 2026");

            await Assertions.Expect(answer)
                .ToContainTextAsync("Nothing was found for everything up to 29 Nov 2026");

            await Assertions.Expect(answer).Not.ToContainTextAsync("£0.00 is in the data");
            await Assertions.Expect(answer).ToContainTextAsync("£9.99 isn't in the data looked up");
            await answer.GetByText("Data", new LocatorGetByTextOptions { Exact = true }).ClickAsync();
            await Assertions.Expect(answer.Locator(".ai-source__facts")).ToContainTextAsync("Money out");
            await Assert.That(await AccessibilityProblemsAsync(page)).IsEmpty();
            await Assert.That(await WhatScrollsSidewaysAsync(page)).IsEmpty();
            await page.ReloadAsync();
            await WaitUntilInteractiveAsync(page);
        }

        await Assert.That(BrowserErrors).IsEmpty();
    }

    [Test]
    [MethodDataSource(typeof(ScreenSize), nameof(ScreenSize.All))]
    public async Task Thinking_IsPerChatAndOnToStartWith(ScreenSize screen)
    {
        // Arrange
        SignedInUser user = await RegisterWithAiAsync();
        IPage page = await OpenAsync(screen, user);
        await GoToAsync(page, "/Ai");
        ILocator think = page.GetByLabel("Think first");
        await Assertions.Expect(think).ToBeCheckedAsync();

        // Act
        await think.ClickAsync();
        await AskAsync(page, FakeOllama.DebtsQuestion);
        await Assertions.Expect(page.Locator(".ai-entry__answer")).ToContainTextAsync("You owe nothing at all.");

        // Assert, kept when it's opened again and on in a new chat
        await page.ReloadAsync();
        await WaitUntilInteractiveAsync(page);
        await Assertions.Expect(think).Not.ToBeCheckedAsync();
        await Assert.That(await AccessibilityProblemsAsync(page)).IsEmpty();
        await Assert.That(await WhatScrollsSidewaysAsync(page)).IsEmpty();
        await StartNewChatAsync(page);
        await Assertions.Expect(think).ToBeCheckedAsync();
        await Assert.That(BrowserErrors).IsEmpty();
    }

    [Test]
    [MethodDataSource(typeof(ScreenSize), nameof(ScreenSize.All))]
    public async Task Source_OpensItsPageWithTheSameFilters(ScreenSize screen)
    {
        // Arrange
        SignedInUser user = await RegisterWithAiAsync();
        IPage page = await OpenAsync(screen, user);
        await GoToAsync(page, "/Ai");
        await AskAsync(page, FakeOllama.TotalsQuestion);

        // Act
        await page.Locator(".ai-source").GetByRole(AriaRole.Link).ClickAsync();

        // Assert, the same when it's loaded straight from its address
        for (int i = 0; i < 2; i++)
        {
            await Assertions.Expect(page.GetByRole(AriaRole.Textbox,
                new PageGetByRoleOptions { Name = "Dates" })).ToHaveValueAsync("Until 29 Nov 2026");

            await Assertions.Expect(Button(page, "Clear")).ToBeVisibleAsync();
            await Assert.That(page.Url).EndsWith("/Reports#to=2026-11-29");
            await page.ReloadAsync();
            await WaitUntilInteractiveAsync(page);
        }

        await Assert.That(BrowserErrors).IsEmpty();
    }

    [Test]
    [MethodDataSource(typeof(ScreenSize), nameof(ScreenSize.All))]
    public async Task RuleAskedFor_OpensDraftedInTheEditor_SavedOnlyByTheUser(ScreenSize screen)
    {
        // Arrange
        string question = $"Never count the corner shop as a transfer ({screen.Name})";

        App.Ollama.AnswerWithTool(question, "draft_rule", new
        {
            conditions = new[] { new { field = "Counterparty", @operator = "Contains", value = "corner shop" } },
            transfer = false
        }, "I've drafted that rule, check and save it from the button below.");

        SignedInUser user = await RegisterWithAiAsync();
        IPage page = await OpenAsync(screen, user);
        await GoToAsync(page, "/Ai");
        await AskAsync(page, question);

        // Act
        await page.GetByRole(AriaRole.Link, new PageGetByRoleOptions { Name = "Check and save the rule" }).ClickAsync();

        // Assert, opened filled in and previewed, saved only once the user saves it
        await Assertions.Expect(page.GetByText("This rule was drafted for you")).ToBeVisibleAsync();

        await Assertions.Expect(page.GetByText("Applying it wouldn't change any of your transactions."))
            .ToBeVisibleAsync();

        await Assertions.Expect(page.GetByLabel("Name", new PageGetByLabelOptions { Exact = true }))
            .ToHaveValueAsync("corner shop");

        await Assertions.Expect(page.GetByLabel("Text", new PageGetByLabelOptions { Exact = true }))
            .ToHaveValueAsync("corner shop");

        await Assert.That(await AccessibilityProblemsAsync(page)).IsEmpty();
        await Assert.That(await RuleCountAsync(user)).IsEqualTo(0);

        await Button(page, "Save").ClickAsync();
        await Assertions.Expect(page.GetByText("corner shop saved")).ToBeVisibleAsync();
        await Assert.That(await RuleCountAsync(user)).IsEqualTo(1);
        await Assert.That(BrowserErrors).IsEmpty();
    }

    [Test]
    [MethodDataSource(typeof(ScreenSize), nameof(ScreenSize.All))]
    public async Task ViewAskedFor_OpensTheTransactionsAskingToSaveIt_SavedOnlyByTheUser(ScreenSize screen)
    {
        // Arrange
        string question = $"Keep my coffee this month as a view ({screen.Name})";

        App.Ollama.AnswerWithTool(question, "draft_saved_view", new
        {
            name = "Coffee",
            text = "coffee",
            period = "this-month"
        }, "I've drafted that view, check and save it from the button below.");

        SignedInUser user = await RegisterWithAiAsync();
        IPage page = await OpenAsync(screen, user);
        await GoToAsync(page, "/Ai");
        await AskAsync(page, question);

        // Act
        await page.GetByRole(AriaRole.Link, new PageGetByRoleOptions { Name = "Check and save the view" }).ClickAsync();

        // Assert, the filters on and the name offered, saved only once the user saves it
        ILocator dialog = page.GetByRole(AriaRole.Dialog);
        await Assertions.Expect(dialog).ToContainTextAsync("Save this drafted view");
        await Assertions.Expect(dialog.GetByRole(AriaRole.Textbox)).ToHaveValueAsync("Coffee");
        await Assert.That(page.Url).DoesNotContain("saveAs");
        await Assert.That(page.Url).Contains("period=this-month");
        await Assert.That(await AccessibilityProblemsAsync(page)).IsEmpty();
        await Assert.That(await ViewCountAsync(user)).IsEqualTo(0);

        await dialog.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "OK", Exact = true }).ClickAsync();
        await Assertions.Expect(page.GetByText("Saved Coffee")).ToBeVisibleAsync();
        await Assert.That(await ViewCountAsync(user)).IsEqualTo(1);
        await Assert.That(BrowserErrors).IsEmpty();
    }

    [Test]
    public async Task Answer_LookupRefused_SaysSo()
    {
        // Arrange
        SignedInUser user = await RegisterWithAiAsync();
        IPage page = await OpenAsync(ScreenSize.Phone, user);
        await GoToAsync(page, "/Ai");

        // Act
        await AskAsync(page, FakeOllama.MadeUpTagQuestion);

        // Assert, the same while it's answered and opened again
        for (int i = 0; i < 2; i++)
        {
            ILocator answer = page.Locator(".ai-entry__answer");
            await Assertions.Expect(answer).ToContainTextAsync(FakeOllama.MadeUpTagAnswer);
            await Assertions.Expect(answer).ToContainTextAsync("Looked for Made Up, there's no such tag");
            await Assertions.Expect(answer.Locator(".ai-source")).ToHaveCountAsync(0);
            await Assert.That(await AccessibilityProblemsAsync(page)).IsEmpty();
            await page.ReloadAsync();
            await WaitUntilInteractiveAsync(page);
        }

        await Assert.That(BrowserErrors).IsEmpty();
    }

    [Test]
    [MethodDataSource(typeof(ScreenSize), nameof(ScreenSize.All))]
    public async Task Conversation_OpenedAgain_ShowsWhatWasSaidAndCarriesOn(ScreenSize screen)
    {
        // Arrange
        SignedInUser user = await RegisterWithAiAsync();
        Guid id = await AskOverApiAsync(user, FakeOllama.DebtsQuestion);
        IPage page = await OpenAsync(screen, user);
        await GoToAsync(page, $"/Ai?chat={id}");
        await Assertions.Expect(page.Locator(".ai-entry__answer")).ToContainTextAsync("You owe nothing at all.");

        // Act
        await AskAsync(page, "And now?");

        // Assert
        await Assertions.Expect(page.Locator(".ai-entry__answer")).ToHaveCountAsync(2);
        await Assertions.Expect(page.GetByText("Thinking")).ToHaveCountAsync(0);
        AiConversation? conversation = await Conversations(user).GetConversationAsync(id, CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(conversation!.Exchanges.Select(static x => x.Question))
                .IsEquivalentTo([FakeOllama.DebtsQuestion, "And now?"]);

            await Assert.That(BrowserErrors).IsEmpty();
        }
    }

    [Test]
    public async Task Answer_WithImagesLinksAndHtml_DrawsThemAsTextAndFetchesNothing()
    {
        // Arrange
        SignedInUser user = await RegisterWithAiAsync();
        IPage page = await OpenAsync(ScreenSize.Desktop, user);
        List<string> outside = [];

        page.Request += (_, request) =>
        {
            if (request.Url.Contains("evil", StringComparison.Ordinal))
            {
                outside.Add(request.Url);
            }
        };

        await GoToAsync(page, "/Ai");

        // Act
        await AskAsync(page, "Anything");

        // Assert
        ILocator text = page.Locator(".ai-markdown");
        await Assertions.Expect(text).ToContainTextAsync("Look stolen here <img src='x'>.");
        await Assertions.Expect(text.Locator("img, a")).ToHaveCountAsync(0);

        using (Assert.Multiple())
        {
            await Assert.That(outside).IsEmpty();
            await Assert.That(BrowserErrors).IsEmpty();
        }
    }

    [Test]
    [MethodDataSource(typeof(ScreenSize), nameof(ScreenSize.All))]
    public async Task OpenedFromAnotherPage_CanBeAsked(ScreenSize screen)
    {
        // Arrange, the browser moves to the page itself here, with nothing the server drew to start from
        SignedInUser user = await RegisterWithAiAsync();
        IPage page = await OpenAsync(screen, user);
        await GoToAsync(page, "/");
        await page.GetByRole(AriaRole.Link, new PageGetByRoleOptions { Name = "Open AI" }).ClickAsync();

        // Act
        await AskAsync(page, FakeOllama.DebtsQuestion);

        // Assert
        await Assertions.Expect(page.Locator(".ai-entry__answer")).ToContainTextAsync("You owe nothing at all.");
        await Assert.That(BrowserErrors).IsEmpty();
    }

    [Test]
    [MethodDataSource(typeof(ScreenSize), nameof(ScreenSize.All))]
    public async Task OpeningAnotherConversation_WhileOneIsAnswered_OpensItAndStopsTheAnswer(ScreenSize screen)
    {
        // Arrange
        SignedInUser user = await RegisterWithAiAsync();
        await AskOverApiAsync(user, FakeOllama.DebtsQuestion);
        IPage page = await OpenAsync(screen, user);
        await GoToAsync(page, "/Ai");
        await AskAsync(page, FakeOllama.ThinkingQuestion);
        await Assertions.Expect(page.GetByText("Thinking")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".ai-conversations__link")).ToHaveCountAsync(2);

        // Act
        if (screen != ScreenSize.Desktop)
        {
            await Button(page, "Conversations").ClickAsync();
        }

        await page.Locator(".ai-conversations__link", new PageLocatorOptions { HasText = FakeOllama.DebtsQuestion })
            .ClickAsync();

        // Assert
        await Assertions.Expect(page.Locator(".ai-entry__answer")).ToContainTextAsync("You owe nothing at all.");
        await WaitUntilLoadedAsync(page);
        await Assert.That(BrowserErrors).IsEmpty();
    }

    [Test]
    public async Task Enter_AsksAndShiftEnterStartsALine()
    {
        // Arrange
        SignedInUser user = await RegisterWithAiAsync();
        IPage page = await OpenAsync(ScreenSize.Desktop, user);
        await GoToAsync(page, "/Ai");
        ILocator question = page.GetByLabel("Your question");

        // Act
        await question.PressSequentiallyAsync("One");
        await question.PressAsync("Shift+Enter");
        await question.PressSequentiallyAsync("Two");
        await question.PressAsync("Enter");

        // Assert
        await Assertions.Expect(page.Locator(".ai-entry__question")).ToHaveTextAsync("One\nTwo");
        await Assertions.Expect(question).ToHaveValueAsync(string.Empty);
        await Assert.That(BrowserErrors).IsEmpty();
    }

    [Test]
    public async Task Phone_ConversationsOpenFromTheHeader()
    {
        // Arrange
        SignedInUser user = await RegisterWithAiAsync();
        await AskOverApiAsync(user, FakeOllama.DebtsQuestion);
        IPage page = await OpenAsync(ScreenSize.Phone, user);
        await GoToAsync(page, "/Ai");
        ILocator conversation = page.Locator(".ai-conversations__link");
        await Assertions.Expect(conversation).ToBeHiddenAsync();

        // Act
        await Button(page, "Conversations").ClickAsync();
        await conversation.ClickAsync();

        // Assert
        await Assertions.Expect(page.Locator(".ai-entry__answer")).ToContainTextAsync("You owe nothing at all.");
        await Assertions.Expect(conversation).ToBeHiddenAsync();
        await Assert.That(BrowserErrors).IsEmpty();
    }

    [Test]
    public async Task Stop_EndsTheAnswerAndAnotherCanBeAsked()
    {
        // Arrange
        SignedInUser user = await RegisterWithAiAsync();
        IPage page = await OpenAsync(ScreenSize.Desktop, user);
        await GoToAsync(page, "/Ai");
        await AskAsync(page, FakeOllama.SlowQuestion);
        await Assertions.Expect(page.GetByText("Thinking")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".ai-conversations__link")).ToHaveCountAsync(1);

        // Act
        await Button(page, "Stop").ClickAsync();

        // Assert
        await Assertions.Expect(page.GetByText("Stopped before it finished.")).ToBeVisibleAsync();
        await WaitForStateAsync(user, AiAnswerState.Stopped);
        await Button(page, "Ask").WaitForAsync();
        await StartNewChatAsync(page);
        await AskAsync(page, FakeOllama.DebtsQuestion);
        await Assertions.Expect(page.Locator(".ai-entry__answer")).ToContainTextAsync("You owe nothing at all.");
        await Assert.That(BrowserErrors).IsEmpty();
    }

    [Test]
    public async Task ModelFails_SaysSoAndKeepsTheQuestion()
    {
        // Arrange
        SignedInUser user = await RegisterWithAiAsync();
        IPage page = await OpenAsync(ScreenSize.Desktop, user);
        await GoToAsync(page, "/Ai");

        // Act
        await AskAsync(page, FakeOllama.BrokenQuestion);

        // Assert
        await Assertions.Expect(page.GetByText("Something went wrong before it finished.")).ToBeVisibleAsync();
        await WaitForStateAsync(user, AiAnswerState.Failed);
    }

    [Test]
    public async Task Conversation_RenamedThenDeleted()
    {
        // Arrange
        SignedInUser user = await RegisterWithAiAsync();
        Guid id = await AskOverApiAsync(user, FakeOllama.DebtsQuestion);
        IPage page = await OpenAsync(ScreenSize.Desktop, user);
        await GoToAsync(page, $"/Ai?chat={id}");

        // Act
        await ChooseActionAsync(page, FakeOllama.DebtsQuestion, "Rename");
        await Dialog(page).GetByLabel("Title").FillAsync("Debts");
        await Button(page, "OK").ClickAsync();

        // Assert
        await Assertions.Expect(page.Locator(".ai-conversations__link")).ToHaveTextAsync("Debts");

        // Act
        await ChooseActionAsync(page, "Debts", "Delete");
        await Dialog(page).GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Delete" }).ClickAsync();

        // Assert
        await Assertions.Expect(page.GetByText("Nothing asked yet.")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".ai-entry")).ToHaveCountAsync(0);

        using (Assert.Multiple())
        {
            await Assert.That(await Conversations(user).GetConversationsAsync(CancellationToken)).IsEmpty();
            await Assert.That(BrowserErrors).IsEmpty();
        }
    }

    [Test]
    [MethodDataSource(typeof(ScreenSize), nameof(ScreenSize.All))]
    public async Task Page_WithAConversation_IsAccessible(ScreenSize screen)
    {
        // Arrange
        SignedInUser user = await RegisterWithAiAsync();
        Guid id = await AskOverApiAsync(user, FakeOllama.DebtsQuestion);
        IPage page = await OpenAsync(screen, user);

        // Act
        await GoToAsync(page, $"/Ai?chat={id}");
        await Assertions.Expect(page.Locator(".ai-entry__answer")).ToBeVisibleAsync();
        await WaitUntilLoadedAsync(page);

        // Assert
        await Assert.That(await AccessibilityProblemsAsync(page)).IsEmpty();
    }

    [Test]
    public async Task Ask_AiTurnedOff_IsForbidden()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();

        // Act and assert
        await Assert.That(await AskStatusAsync(user, new AskAi { Question = "Hello" }))
            .IsEqualTo(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Ask_EmptyQuestion_IsABadRequest()
    {
        // Arrange
        SignedInUser user = await RegisterWithAiAsync();

        // Act and assert
        await Assert.That(await AskStatusAsync(user, new AskAi { Question = " " }))
            .IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task SomeoneElsesConversation_CantBeReadCarriedOnRenamedOrDeleted()
    {
        // Arrange
        SignedInUser owner = await RegisterWithAiAsync();
        Guid id = await AskOverApiAsync(owner, FakeOllama.DebtsQuestion);
        SignedInUser other = await RegisterWithAiAsync();

        // Act
        AiConversation? read = await Conversations(other).GetConversationAsync(id, CancellationToken);
        HttpStatusCode? asked = await AskStatusAsync(other, new AskAi { ConversationId = id, Question = "Hello" });

        bool renamed = await Conversations(other).RenameConversationAsync(id,
            new RenameAiConversation { Title = "Mine" }, CancellationToken);

        bool deleted = await Conversations(other).DeleteConversationAsync(id, CancellationToken);
        await Conversations(other).DeleteAllConversationsAsync(CancellationToken);

        // Assert
        AiConversation? still = await Conversations(owner).GetConversationAsync(id, CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(read).IsNull();
            await Assert.That(asked).IsEqualTo(HttpStatusCode.NotFound);
            await Assert.That(renamed).IsFalse();
            await Assert.That(deleted).IsFalse();
            await Assert.That(still!.Exchanges).Count().IsEqualTo(1);
        }
    }

    [Test]
    public async Task Ask_WhileAnotherAnswerIsOnItsWay_IsAConflict()
    {
        // Arrange
        SignedInUser user = await RegisterWithAiAsync();
        using CancellationTokenSource stop = new();

        await using IAsyncEnumerator<AiChatUpdate> first = Chat(user)
            .AskAsync(new AskAi { Question = FakeOllama.SlowQuestion }, stop.Token)
            .GetAsyncEnumerator(stop.Token);

        await first.MoveNextAsync();

        // Act
        HttpStatusCode? second = await AskStatusAsync(user, new AskAi { Question = "Hello" });
        await stop.CancelAsync();

        // Assert
        await Assert.That(second).IsEqualTo(HttpStatusCode.Conflict);
    }

    /// <summary>
    /// A new user with AI on and a model to use.
    /// </summary>
    private async Task<SignedInUser> RegisterWithAiAsync()
    {
        await new AiModelSettingsApiClient(Http(App.FirstUser)).SaveSettingsAsync(
            new SaveAiModelSettings { Allowed = [FakeOllama.BigModel], Default = FakeOllama.BigModel },
            CancellationToken);

        SignedInUser user = await RegisterUserAsync();
        await new AiApiClient(Http(user)).ChangeOptInAsync(new ChangeAiOptIn { OptedIn = true }, CancellationToken);

        return user;
    }

    /// <summary>
    /// Asks over the API and waits for the answer.
    /// </summary>
    /// <returns>The conversation.</returns>
    private async Task<Guid> AskOverApiAsync(SignedInUser user, string question)
    {
        List<AiChatUpdate> updates = await Chat(user).AskAsync(new AskAi { Question = question }, CancellationToken)
            .ToListAsync(CancellationToken);

        return updates[0].Conversation!.Id;
    }

    /// <summary>
    /// What asking answers, null when it's taken.
    /// </summary>
    private async Task<HttpStatusCode?> AskStatusAsync(SignedInUser user, AskAi ask)
    {
        try
        {
            await Chat(user).AskAsync(ask, CancellationToken).FirstAsync(CancellationToken);

            return null;
        }
        catch (HttpRequestException ex)
        {
            return ex.StatusCode;
        }
    }

    /// <summary>
    /// Until the user's only answer has been saved as it ended, which is just after the page is told.
    /// </summary>
    private async Task WaitForStateAsync(SignedInUser user, AiAnswerState state)
    {
        for (int i = 0; i < 50; i++)
        {
            AiConversationSummary summary =
                (await Conversations(user).GetConversationsAsync(CancellationToken)).Single();

            AiConversation? conversation =
                await Conversations(user).GetConversationAsync(summary.Id, CancellationToken);

            if (conversation!.Exchanges.Single().Answer?.State == state)
            {
                return;
            }

            await Task.Delay(100, CancellationToken);
        }

        Assert.Fail($"The answer was never saved as {state}");
    }

    private static async Task AskAsync(IPage page, string question)
    {
        await page.GetByLabel("Your question").FillAsync(question);
        await Button(page, "Ask").ClickAsync();
    }

    private static Task StartNewChatAsync(IPage page) =>
        page.GetByRole(AriaRole.Link, new PageGetByRoleOptions { Name = "New chat" }).ClickAsync();

    private static async Task ChooseActionAsync(IPage page, string title, string action)
    {
        await Button(page, $"Actions for {title}").ClickAsync();
        await page.GetByRole(AriaRole.Menuitem, new PageGetByRoleOptions { Name = action }).ClickAsync();
    }

    private IHttpClientFactory Http(SignedInUser user) => ApiFor(user).Get<IHttpClientFactory>();

    private AiChatApiClient Chat(SignedInUser user) => new(Http(user));

    private AiConversationApiClient Conversations(SignedInUser user) => new(Http(user));

    /// <summary>
    /// How many rules the user has, read over the API.
    /// </summary>
    private async Task<int> RuleCountAsync(SignedInUser user) =>
        await ApiFor(user).Get<IRulesService>().GetRulesAsync(CancellationToken).CountAsync(CancellationToken);

    /// <summary>
    /// How many saved views the user has, read over the API.
    /// </summary>
    private async Task<int> ViewCountAsync(SignedInUser user) =>
        (await ApiFor(user).Get<ISavedViewsService>().GetSavedViewsAsync(CancellationToken)).Count;
}
