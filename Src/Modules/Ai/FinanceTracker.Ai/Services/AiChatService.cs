using System.Runtime.CompilerServices;
using FinanceTracker.Ai.Chat;
using FinanceTracker.Ai.Contracts;
using FinanceTracker.Ai.Contracts.Chat;
using FinanceTracker.Ai.Providers;
using FinanceTracker.Ai.Tools;
using FinanceTracker.Contracts;
using FinanceTracker.Infrastructure.Common;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace FinanceTracker.Ai.Services;

/// <inheritdoc cref="IAiChatService"/>
/// <param name="currentUser">The signed in user.</param>
/// <param name="aiService">Says whether they've turned AI on.</param>
/// <param name="modelService">Gives the models they can use.</param>
/// <param name="conversationService">Saves the questions and answers.</param>
/// <param name="provider">Runs the models.</param>
/// <param name="tools">What a model can call.</param>
/// <param name="answersInProgress">Keeps each user to one answer at a time.</param>
/// <param name="services">The request's services, so the tools run as the user.</param>
/// <param name="timeProvider">The clock, whose time zone today is in.</param>
/// <param name="logger">Logs failures, never what was said.</param>
public sealed class AiChatService(ICurrentUser currentUser, IAiService aiService, IAiModelService modelService,
    IConversationService conversationService, IAiProvider provider, IAiTools tools,
    IAnswersInProgress answersInProgress, IServiceProvider services, TimeProvider timeProvider,
    ILogger<AiChatService> logger) : IAiChatService
{
    /// <summary>
    /// How many times a model may call tools for one answer. After that it's asked once more without them, so it has
    /// to answer.
    /// </summary>
    private const int MostRounds = 8;

    /// <inheritdoc/>
    /// <exception cref="ArgumentException">The question is empty or too long.</exception>
    /// <exception cref="AiTurnedOffException">AI isn't turned on, or the chat is off.</exception>
    /// <exception cref="AiBusyException">The user already has an answer on its way.</exception>
    /// <exception cref="AiProviderUnavailableException">The provider couldn't be reached.</exception>
    /// <exception cref="NotFoundException">The conversation isn't the user's, or they can't use the model.</exception>
    public async IAsyncEnumerable<AiChatUpdate> AskAsync(AskAi ask,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        ChatMessage question = QuestionOf(ask);
        await CheckTurnedOnAsync(cancellationToken);
        using IDisposable inProgress = answersInProgress.Start(currentUser.UserId);

        AnsweringModel model = await ChooseModelAsync(ask.Model, cancellationToken);
        List<ChatTurn> earlier = await conversationService.GetTurnsAsync(ask.ConversationId, cancellationToken);

        AiConversationSummary conversation =
            await conversationService.SaveQuestionAsync(ask.ConversationId, question, ask.Think,
                cancellationToken);

        long asked = timeProvider.GetTimestamp();
        List<ChatResponseUpdate> arrived = [];
        AiAnswerState state = AiAnswerState.Stopped;
        AiFailure? failure = null;
        AiAnswerStats stats;
        IList<ChatMessage> messages;

        try
        {
            yield return new AiChatUpdate
            {
                Kind = AiChatUpdateKind.Started,
                Conversation = conversation,
                Provider = model.Provider.ToString(),
                Model = model.Name
            };

            DateOnly today = DateOnly.FromDateTime(timeProvider.GetLocalNow().DateTime);

            List<ChatMessage> prompt = ChatPrompt.Create(earlier, question, tools.Functions, provider.ContextLength,
                today);

            ChatOptions options = new() { Tools = [.. tools.Functions] };
            SourceFinder sources = new();
            RefusalFinder refusals = new();

            using IChatClient client = CreateClient(model.Name, ThinkFor(model, ask));

            await using IAsyncEnumerator<ChatResponseUpdate> updates = client
                .GetStreamingResponseAsync(prompt, options, cancellationToken)
                .GetAsyncEnumerator(cancellationToken);

            while (true)
            {
                try
                {
                    if (!await updates.MoveNextAsync())
                    {
                        // Some clients end as if they'd finished when they're cancelled, rather than throwing
                        if (!cancellationToken.IsCancellationRequested)
                        {
                            state = AiAnswerState.Complete;
                        }

                        break;
                    }
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    state = AiAnswerState.Failed;
                    failure = provider.FailureOf(ex);
                    logger.LogAnswerFailed(model.Name, failure.Value, ex.GetType().FullName);
                    break;
                }

                arrived.Add(updates.Current);

                foreach (AIContent content in updates.Current.Contents)
                {
                    if (ToUpdate(content, sources, refusals) is { } update)
                    {
                        yield return update;
                    }
                }
            }
        }
        finally
        {
            ChatResponse answer = arrived.ToChatResponse();
            messages = answer.Messages;

            stats = new AiAnswerStats(timeProvider.GetUtcNow().UtcDateTime, timeProvider.GetElapsedTime(asked),
                answer.Usage?.InputTokenCount, answer.Usage?.OutputTokenCount);

            // Kept even when the user stopped it, so not with their token
            await conversationService.SaveAnswerAsync(conversation.Id, messages, model, state, stats,
                CancellationToken.None);
        }

        if (state != AiAnswerState.Stopped)
        {
            yield return new AiChatUpdate
            {
                Kind = AiChatUpdateKind.Finished,
                State = state,
                Failure = failure,
                Stats = stats,
                Checks = AmountChecker.Check(ChatTurn.TextOf(messages), messages.SelectMany(static x => x.Contents))
            };
        }
    }

    /// <summary>
    /// The question to ask.
    /// </summary>
    /// <param name="ask">What was sent.</param>
    /// <exception cref="ArgumentException">It's empty or too long.</exception>
    private static ChatMessage QuestionOf(AskAi ask)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ask.Question);

        if (ask.Question.Length > AskAi.QuestionMaxLength)
        {
            throw new ArgumentException("The question is too long.", nameof(ask));
        }

        return new ChatMessage(ChatRole.User, ask.Question.Trim());
    }

    /// <summary>
    /// What the user sees of something from the model, null for nothing.
    /// </summary>
    /// <param name="content">What came from the model.</param>
    /// <param name="sources">Finds what the answer was worked out from.</param>
    /// <param name="refusals">Finds the lookups refused.</param>
    private static AiChatUpdate? ToUpdate(AIContent content, SourceFinder sources, RefusalFinder refusals)
    {
        string? refused = refusals.Find(content);

        if (refused is not null)
        {
            return new AiChatUpdate { Kind = AiChatUpdateKind.Refused, Refused = refused };
        }

        AiSource? source = sources.Find(content);

        if (source is not null)
        {
            return new AiChatUpdate { Kind = AiChatUpdateKind.Source, Source = source };
        }

        if (content is FunctionCallContent call)
        {
            return new AiChatUpdate { Kind = AiChatUpdateKind.LookingUp, LookingUp = ToolLabel.For(call.Name) };
        }

        if (content is TextContent { Text.Length: > 0 } text)
        {
            return new AiChatUpdate { Kind = AiChatUpdateKind.Text, Text = text.Text };
        }

        return null;
    }

    /// <summary>
    /// Refuses a user without AI turned on, and everyone when the chat is off.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="AiTurnedOffException">AI isn't turned on, or the chat is off.</exception>
    private async Task CheckTurnedOnAsync(CancellationToken cancellationToken)
    {
        AiStatus status = await aiService.GetStatusAsync(cancellationToken);

        if (status is not { ChatEnabled: true, OptedIn: true })
        {
            throw new AiTurnedOffException();
        }
    }

    /// <summary>
    /// The model to ask.
    /// </summary>
    /// <param name="name">The one asked for, null for the user's usual.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="AiProviderUnavailableException">The provider couldn't be reached.</exception>
    /// <exception cref="NotFoundException">They can't use it, or have none to use.</exception>
    private async Task<AnsweringModel> ChooseModelAsync(string? name, CancellationToken cancellationToken)
    {
        AiModels models = await modelService.GetModelsAsync(cancellationToken);

        if (!models.Reachable)
        {
            throw new AiProviderUnavailableException($"{provider.Kind} couldn't be reached.");
        }

        string? wanted = name ?? models.Current;

        AiModel model = models.Models.FirstOrDefault(x => x.Name == wanted)
                        ?? throw new NotFoundException("No model the user can use was found.");

        return new AnsweringModel(provider.Kind, model.Name, model.CanThink);
    }

    /// <summary>
    /// Whether the model thinks before it answers, null for one that can't be told.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="ask">What was asked for.</param>
    private static bool? ThinkFor(AnsweringModel model, AskAi ask)
    {
        if (!model.CanThink)
        {
            return null;
        }

        return ask.Think;
    }

    /// <summary>
    /// A client for the model that calls the tools as the user. Nothing said is logged or put in telemetry, whatever
    /// the environment asks for.
    /// </summary>
    /// <param name="model">The model's name.</param>
    /// <param name="think">Whether it thinks before it answers, null for one that can't be told.</param>
    private IChatClient CreateClient(string model, bool? think) =>
        new ChatClientBuilder(provider.CreateChatClient(model, think))
            .UseFunctionInvocation(NullLoggerFactory.Instance,
                static client => client.MaximumIterationsPerRequest = MostRounds)
            .UseOpenTelemetry(NullLoggerFactory.Instance, AiTelemetry.SourceName,
                static client => client.EnableSensitiveData = false)
            .Build(services);
}
