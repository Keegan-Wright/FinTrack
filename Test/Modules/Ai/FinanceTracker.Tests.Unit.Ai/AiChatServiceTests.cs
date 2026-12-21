using System.Text.Json;
using FinanceTracker.Ai.Chat;
using FinanceTracker.Ai.Contracts;
using FinanceTracker.Ai.Contracts.Chat;
using FinanceTracker.Ai.Persistence;
using FinanceTracker.Ai.Providers;
using FinanceTracker.Ai.Services;
using FinanceTracker.Contracts;
using FinanceTracker.Tests.Unit.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using TUnit.Assertions.Enums;

namespace FinanceTracker.Tests.Unit.Ai;

public class AiChatServiceTests : AiChatTestBase
{
    /// <summary>
    /// A new call each time, as it's marked handled once it's been answered.
    /// </summary>
    private static object[] CallsDebts => [new FunctionCallContent("call-1", "get_debts")];

    [Test]
    public async Task AskAsync_ModelCallsATool_StreamsTheAnswerWithItsSource()
    {
        // Act
        List<AiChatUpdate> updates = await AskAsync(new AskAi { Question = "How much do I owe?" },
            CallsDebts, ["You owe ", "4,200."]);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(updates.Select(static x => x.Kind)).IsEquivalentTo([
                AiChatUpdateKind.Started, AiChatUpdateKind.LookingUp, AiChatUpdateKind.Source, AiChatUpdateKind.Text,
                AiChatUpdateKind.Text, AiChatUpdateKind.Finished
            ], CollectionOrdering.Matching);
            await Assert.That(updates[0].Model).IsEqualTo(Model);
            await Assert.That(updates[0].Provider).IsEqualTo("Ollama");
            await Assert.That(updates[1].LookingUp).IsEqualTo("Debts");
            await Assert.That(updates[2].Source!.Name).IsEqualTo("Debts");
            await Assert.That(updates[2].Source!.Path).IsEqualTo("/Debts");
            await Assert.That(updates[5].State).IsEqualTo(AiAnswerState.Complete);
        }
    }

    [Test]
    public async Task AskAsync_IsSavedAsItWasAnswered()
    {
        // Act
        await AskAsync(new AskAi { Question = " How much do I owe? " }, CallsDebts, ["You owe ", "4,200."]);

        // Assert
        AiConversation conversation = await OnlyConversationAsync();
        AiExchange exchange = conversation.Exchanges.Single();
        using (Assert.Multiple())
        {
            await Assert.That(conversation.Title).IsEqualTo("How much do I owe?");
            await Assert.That(exchange.Question).IsEqualTo("How much do I owe?");
            await Assert.That(exchange.AskedAt).IsEqualTo(Now);
            await Assert.That(exchange.Answer!.Text).IsEqualTo("You owe 4,200.");
            await Assert.That(exchange.Answer.State).IsEqualTo(AiAnswerState.Complete);
            await Assert.That(exchange.Answer.Model).IsEqualTo(Model);
            await Assert.That(exchange.Answer.Sources.Single().Path).IsEqualTo("/Debts");
            await Assert.That(exchange.Answer.Sources.Single().Data.Tables.Single().Rows.Single()).Contains("Car loan");
        }
    }

    [Test]
    public async Task AskAsync_ChecksTheAmountsAgainstTheDataAndKeepsThat()
    {
        // Arrange
        using CultureScope culture = new("en-GB");

        // Act
        List<AiChatUpdate> updates = await AskAsync(new AskAi { Question = "How much do I owe?" },
            CallsDebts, ["You owe £4,200, about £350.00 a month."]);

        // Assert
        AiAnswer answer = (await OnlyConversationAsync()).Exchanges.Single().Answer!;
        AiAmountCheck[] expected = [new("£4,200", "Debts"), new("£350.00", null)];
        using (Assert.Multiple())
        {
            await Assert.That(updates[^1].Checks).IsEquivalentTo(expected);
            await Assert.That(answer.Checks).IsEquivalentTo(expected);
        }
    }

    [Test]
    [Arguments(true, true, true)]
    [Arguments(true, false, false)]
    [Arguments(false, true, null)]
    [Arguments(false, false, null)]
    public async Task AskAsync_TellsOnlyAModelThatCanThinkWhetherTo(bool canThink, bool think, bool? told)
    {
        // Arrange
        Provider.Install(Model, thinking: canThink);

        // Act
        await AskAsync(new AskAi { Question = "How much?", Think = think }, ["4,200."]);

        // Assert
        await Assert.That(Provider.ToldToThink).IsEqualTo(told);
    }

    [Test]
    public async Task AskAsync_ThinkingIsKeptWithTheConversationAsLastAsked()
    {
        // Arrange
        await AskAsync(new AskAi { Question = "How much?", Think = true }, ["4,200."]);
        AiConversation first = await OnlyConversationAsync();

        // Act
        await AskAsync(new AskAi { ConversationId = first.Id, Question = "And now?", Think = false }, ["4,200."]);

        // Assert
        AiConversation second = await OnlyConversationAsync();
        using (Assert.Multiple())
        {
            await Assert.That(first.Think).IsTrue();
            await Assert.That(second.Think).IsFalse();
        }
    }

    [Test]
    public async Task AskAsync_AddsUpTheTokensOfEveryRoundAndKeepsThemWithHowLongItTook()
    {
        // Act
        List<AiChatUpdate> updates = await AskAsync(new AskAi { Question = "How much do I owe?" },
            [new FunctionCallContent("call-1", "get_debts"), Usage(1000, 50)], ["You owe 4,200.", Usage(1200, 20)]);

        // Assert
        AiAnswerStats? told = updates[^1].Stats;
        AiAnswerStats? kept = (await OnlyConversationAsync()).Exchanges.Single().Answer!.Stats;
        using (Assert.Multiple())
        {
            await Assert.That(told!.TokensRead).IsEqualTo(2200);
            await Assert.That(told.TokensWritten).IsEqualTo(70);
            await Assert.That(told.EndedAt).IsEqualTo(Now);
            await Assert.That(told.Duration).IsGreaterThan(TimeSpan.Zero);
            // Kept to the millisecond
            await Assert.That(kept).IsEqualTo(told with
            {
                Duration = TimeSpan.FromMilliseconds((long)told.Duration.TotalMilliseconds)
            });
        }
    }

    [Test]
    public async Task AskAsync_ProviderDoesntSayTheTokens_HasNone()
    {
        // Act
        List<AiChatUpdate> updates = await AskAsync(new AskAi { Question = "How much?" }, ["4,200."]);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(updates[^1].Stats!.TokensRead).IsNull();
            await Assert.That(updates[^1].Stats!.TokensWritten).IsNull();
        }
    }

    [Test]
    public async Task AskAsync_CarryingOn_SendsTheLatestAnswerWithItsToolsAndKeepsOneConversation()
    {
        // Arrange
        await AskAsync(new AskAi { Question = "How much do I owe?" }, CallsDebts, ["You owe 4,200."]);
        Guid id = (await OnlyConversationAsync()).Id;

        // Room for its tool results whatever the tools take, LittleRoom covers what's dropped without
        Provider.ContextLength = 32768;

        // Act
        await AskAsync(new AskAi { ConversationId = id, Question = "On what?" }, ["The car loan."]);

        // Assert
        List<ChatMessage> sent = ((StreamingChatClient)Provider.Client!).Requests.Single();
        AiConversation conversation = await OnlyConversationAsync();
        using (Assert.Multiple())
        {
            await Assert.That(sent[0].Role).IsEqualTo(ChatRole.System);
            await Assert.That(sent[1].Text).IsEqualTo("How much do I owe?");
            await Assert.That(sent.SelectMany(static x => x.Contents).OfType<FunctionResultContent>().Single().Result!
                .ToString()).Contains("Car loan");
            await Assert.That(sent[^1].Text).IsEqualTo("On what?");
            await Assert.That(conversation.Exchanges.Select(static x => x.Answer!.Text))
                .IsEquivalentTo(["You owe 4,200.", "The car loan."], CollectionOrdering.Matching);
        }
    }

    [Test]
    public async Task AskAsync_LaterStill_SendsOlderAnswersWithoutTheirTools()
    {
        // Arrange
        await AskAsync(new AskAi { Question = "How much do I owe?" }, CallsDebts, ["You owe 4,200."]);
        Guid id = (await OnlyConversationAsync()).Id;
        await AskAsync(new AskAi { ConversationId = id, Question = "On what?" }, ["The car loan."]);

        // Act
        await AskAsync(new AskAi { ConversationId = id, Question = "Anything else?" }, ["No."]);

        // Assert
        List<ChatMessage> sent = ((StreamingChatClient)Provider.Client!).Requests.Single();
        using (Assert.Multiple())
        {
            await Assert.That(sent.SelectMany(static x => x.Contents).OfType<FunctionResultContent>()).IsEmpty();
            await Assert.That(sent.Skip(1).Where(static x => x.Text.Length > 0).Select(static x => x.Text))
                .IsEquivalentTo(
                    ["How much do I owe?", "You owe 4,200.", "On what?", "The car loan.", "Anything else?"],
                    CollectionOrdering.Matching);
        }
    }

    [Test]
    public async Task AskAsync_LittleRoom_SendsOnlyTheQuestion()
    {
        // Arrange
        await AskAsync(new AskAi { Question = "How much do I owe?" }, CallsDebts, ["You owe 4,200."]);
        Guid id = (await OnlyConversationAsync()).Id;
        Provider.ContextLength = 1024;

        // Act
        await AskAsync(new AskAi { ConversationId = id, Question = "On what?" }, ["The car loan."]);

        // Assert
        List<ChatMessage> sent = ((StreamingChatClient)Provider.Client!).Requests.Single();
        await Assert.That(sent.Select(static x => x.Role))
            .IsEquivalentTo([ChatRole.System, ChatRole.User], CollectionOrdering.Matching);
    }

    [Test]
    public async Task AskAsync_FailsPartWay_KeepsWhatArrivedAndSaysWhy()
    {
        // Act
        List<AiChatUpdate> updates = await AskAsync(new AskAi { Question = "How much do I owe?" },
            ["You owe ", new HttpRequestException("secret text")]);

        // Assert
        AiAnswer answer = (await OnlyConversationAsync()).Exchanges.Single().Answer!;
        using (Assert.Multiple())
        {
            await Assert.That(updates[^1].State).IsEqualTo(AiAnswerState.Failed);
            await Assert.That(updates[^1].Failure).IsEqualTo(AiFailure.Unavailable);
            await Assert.That(answer.Text).IsEqualTo("You owe ");
            await Assert.That(answer.State).IsEqualTo(AiAnswerState.Failed);
        }
    }

    [Test]
    public async Task AskAsync_Fails_NeverLogsWhatWasSaid()
    {
        // Arrange
        FakeLogger<AiChatService> logger = new();
        Logger = logger;

        // Act
        await AskAsync(new AskAi { Question = "private question" }, ["private answer",
            new InvalidOperationException("private message")]);

        // Assert
        FakeLogRecord record = logger.Collector.GetSnapshot().Single();
        using (Assert.Multiple())
        {
            await Assert.That(record.Level).IsEqualTo(LogLevel.Warning);
            await Assert.That(record.Message).DoesNotContain("private");
            await Assert.That(record.Exception).IsNull();
        }
    }

    [Test]
    public async Task AskAsync_FailsWithNothingArrived_IsSavedAsFailed()
    {
        // Act
        await AskAsync(new AskAi { Question = "How much do I owe?" }, [new InvalidOperationException()]);

        // Assert
        AiAnswer answer = (await OnlyConversationAsync()).Exchanges.Single().Answer!;
        using (Assert.Multiple())
        {
            await Assert.That(answer.Text).IsEmpty();
            await Assert.That(answer.State).IsEqualTo(AiAnswerState.Failed);
        }
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task AskAsync_Cancelled_KeepsWhatArrivedAsStopped(bool endsQuietly)
    {
        // Arrange
        using CancellationTokenSource stop = new();
        Provider.Client = new StreamingChatClient(["You owe ", "4,200."]) { EndsQuietlyWhenCancelled = endsQuietly };

        // Act
        await foreach (AiChatUpdate update in Chat().AskAsync(new AskAi { Question = "How much?" }, stop.Token))
        {
            if (update.Kind == AiChatUpdateKind.Text)
            {
                await stop.CancelAsync();
            }
        }

        // Assert
        AiAnswer answer = (await OnlyConversationAsync()).Exchanges.Single().Answer!;
        using (Assert.Multiple())
        {
            await Assert.That(answer.Text).IsEqualTo("You owe ");
            await Assert.That(answer.State).IsEqualTo(AiAnswerState.Stopped);
        }
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task AskAsync_CancelledBeforeAnythingArrived_IsStopped(bool endsQuietly)
    {
        // Arrange
        using CancellationTokenSource stop = new();
        Provider.Client = new StreamingChatClient(["4,200."])
        {
            EndsQuietlyWhenCancelled = endsQuietly,
            BeforeEach = () => stop.Cancel()
        };

        // Act
        List<AiChatUpdateKind> kinds = [];
        await foreach (AiChatUpdate update in Chat().AskAsync(new AskAi { Question = "How much?" }, stop.Token))
        {
            kinds.Add(update.Kind);
        }

        // Assert
        AiAnswer answer = (await OnlyConversationAsync()).Exchanges.Single().Answer!;
        using (Assert.Multiple())
        {
            await Assert.That(kinds).IsEquivalentTo([AiChatUpdateKind.Started]);
            await Assert.That(answer.State).IsEqualTo(AiAnswerState.Stopped);
        }
    }

    [Test]
    public async Task AskAsync_NoLongerRead_KeepsWhatArrivedAsStopped()
    {
        // Arrange
        Provider.Client = new StreamingChatClient(["You owe ", "4,200."]);

        // Act
        await foreach (AiChatUpdate update in Chat().AskAsync(new AskAi { Question = "How much?" },
                           CancellationToken))
        {
            if (update.Kind == AiChatUpdateKind.Text)
            {
                break;
            }
        }

        // Assert
        AiAnswer answer = (await OnlyConversationAsync()).Exchanges.Single().Answer!;
        await Assert.That(answer.State).IsEqualTo(AiAnswerState.Stopped);
    }

    [Test]
    public async Task AskAsync_AfterOneStoppedMidCall_LeavesTheUnansweredCallOut()
    {
        // Arrange
        Guid id = (await new ConversationService(CurrentUser, ContextFactory, TimeProvider.System).SaveQuestionAsync(
            null, new ChatMessage(ChatRole.User, "How much?"), think: false, CancellationToken)).Id;
        await new ConversationService(CurrentUser, ContextFactory, TimeProvider.System).SaveAnswerAsync(id,
            [new ChatMessage(ChatRole.Assistant, [new FunctionCallContent("call-1", "get_debts")])],
            new AnsweringModel(AiProviderKind.Ollama, Model, CanThink: false), AiAnswerState.Stopped,
            new AiAnswerStats(Now, TimeSpan.FromSeconds(1), null, null), CancellationToken);

        // Act
        await AskAsync(new AskAi { ConversationId = id, Question = "And now?" }, ["4,200."]);

        // Assert
        List<ChatMessage> sent = ((StreamingChatClient)Provider.Client!).Requests.Single();
        await Assert.That(sent.SelectMany(static x => x.Contents).OfType<FunctionCallContent>()).IsEmpty();
    }

    [Test]
    public async Task AskAsync_ModelNeverStopsCallingTools_HasToAnswerInTheEnd()
    {
        // Arrange
        object[][] rounds = Enumerable.Range(0, 8)
            .Select(static x => new object[] { new FunctionCallContent($"call-{x}", "get_debts") })
            .Append(["Enough."])
            .ToArray();

        // Act
        List<AiChatUpdate> updates = await AskAsync(new AskAi { Question = "How much do I owe?" }, rounds);

        // Assert
        StreamingChatClient client = (StreamingChatClient)Provider.Client!;
        using (Assert.Multiple())
        {
            await Assert.That(client.Requests).Count().IsEqualTo(9);
            await Assert.That(client.ToolCounts[^1]).IsEqualTo(0);
            await Assert.That(updates.Count(static x => x.Kind == AiChatUpdateKind.Source)).IsEqualTo(1);
            await Assert.That(updates[^1].State).IsEqualTo(AiAnswerState.Complete);
        }
    }

    [Test]
    public async Task AskAsync_Reasoning_IsNeitherShownNorSaved()
    {
        // Act
        List<AiChatUpdate> updates = await AskAsync(new AskAi { Question = "How much?" },
            [new TextReasoningContent("thinking hard"), "4,200."]);

        // Assert
        await using FinanceTrackerAiContext context = ContextFactory.CreateDbContext();
        List<MessageEntity> saved = await context.Messages.ToListAsync(CancellationToken);
        using (Assert.Multiple())
        {
            await Assert.That(JsonSerializer.Serialize(updates)).DoesNotContain("thinking hard");
            await Assert.That(saved.Any(static x => x.Content.Contains("thinking hard"))).IsFalse();
        }
    }

    [Test]
    public async Task AskAsync_AiTurnedOff_IsRefusedAndNothingSaved()
    {
        // Arrange
        await Ai().ChangeOptInAsync(new ChangeAiOptIn { OptedIn = false }, CancellationToken);

        // Act and assert
        await Assert.That(async () => await AskAsync(new AskAi { Question = "How much?" }, ["4,200."]))
            .Throws<AiTurnedOffException>();
        await Assert.That(await Conversations().GetConversationsAsync(CancellationToken)).IsEmpty();
    }

    [Test]
    public async Task AskAsync_ChatOff_IsRefusedAndNothingSaved()
    {
        // Arrange
        Settings = McpOnly;

        // Act and assert
        await Assert.That(async () => await AskAsync(new AskAi { Question = "How much?" }, ["4,200."]))
            .Throws<AiTurnedOffException>();
        await Assert.That(await Conversations().GetConversationsAsync(CancellationToken)).IsEmpty();
    }

    [Test]
    public async Task AskAsync_AnotherAnswerOnItsWay_IsRefused()
    {
        // Arrange
        using IDisposable answer = AnswersInProgress.Start(CurrentUser.UserId);

        // Act and assert
        await Assert.That(async () => await AskAsync(new AskAi { Question = "How much?" }, ["4,200."]))
            .Throws<AiBusyException>();
    }

    [Test]
    public async Task AskAsync_AfterOneFailed_CanAskAgain()
    {
        // Arrange
        await AskAsync(new AskAi { Question = "How much?" }, [new InvalidOperationException()]);

        // Act
        List<AiChatUpdate> updates = await AskAsync(new AskAi { Question = "And now?" }, ["4,200."]);

        // Assert
        await Assert.That(updates[^1].State).IsEqualTo(AiAnswerState.Complete);
    }

    [Test]
    public async Task AskAsync_SomeoneElsesConversation_IsNotFound()
    {
        // Arrange
        await AskAsync(new AskAi { Question = "How much?" }, ["4,200."]);
        Guid id = (await OnlyConversationAsync()).Id;
        CurrentUser.UserId = Guid.NewGuid();
        await Ai().ChangeOptInAsync(new ChangeAiOptIn { OptedIn = true }, CancellationToken);

        // Act and assert
        await Assert.That(async () => await AskAsync(new AskAi { ConversationId = id, Question = "And?" }, ["No."]))
            .Throws<NotFoundException>();
    }

    [Test]
    public async Task AskAsync_AnotherAllowedModel_AnswersWithIt()
    {
        // Act
        List<AiChatUpdate> updates = await AskAsync(new AskAi { Question = "How much?", Model = OtherModel },
            ["4,200."]);

        // Assert
        await Assert.That(updates[0].Model).IsEqualTo(OtherModel);
    }

    [Test]
    public async Task AskAsync_ModelNotAllowed_IsNotFoundAndNothingSaved()
    {
        // Arrange
        Provider.Install("mistral:7b");

        // Act and assert
        await Assert.That(async () =>
                await AskAsync(new AskAi { Question = "How much?", Model = "mistral:7b" }, ["4,200."]))
            .Throws<NotFoundException>();
        await Assert.That(await Conversations().GetConversationsAsync(CancellationToken)).IsEmpty();
    }

    [Test]
    public async Task AskAsync_ProviderDown_IsRefusedAndNothingSaved()
    {
        // Arrange
        Provider.Down = true;

        // Act and assert
        await Assert.That(async () => await AskAsync(new AskAi { Question = "How much?" }, ["4,200."]))
            .Throws<AiProviderUnavailableException>();
        await Assert.That(await Conversations().GetConversationsAsync(CancellationToken)).IsEmpty();
    }

    [Test]
    [Arguments(0)]
    [Arguments(AskAi.QuestionMaxLength + 1)]
    public async Task AskAsync_QuestionEmptyOrTooLong_IsRefused(int length)
    {
        // Act and assert
        await Assert.That(async () => await AskAsync(new AskAi { Question = new string('a', length) }, ["4,200."]))
            .Throws<ArgumentException>();
    }

    [Test]
    public async Task AskAsync_ConversationDeletedMeanwhile_DropsTheAnswer()
    {
        // Arrange
        Provider.Client = new StreamingChatClient(["You owe ", "4,200."]);

        // Act
        await foreach (AiChatUpdate update in Chat().AskAsync(new AskAi { Question = "How much?" },
                           CancellationToken))
        {
            if (update.Kind == AiChatUpdateKind.Started)
            {
                await Conversations().DeleteAllConversationsAsync(CancellationToken);
            }
        }

        // Assert
        await using FinanceTrackerAiContext context = ContextFactory.CreateDbContext();
        await Assert.That(await context.Messages.AnyAsync(CancellationToken)).IsFalse();
    }

    private static UsageContent Usage(int read, int written) =>
        new(new UsageDetails { InputTokenCount = read, OutputTokenCount = written });
}
