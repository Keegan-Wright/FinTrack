using System.Text.Json.Nodes;
using FinanceTracker.Ai.Chat;
using FinanceTracker.Ai.Contracts;
using FinanceTracker.Ai.Contracts.Reviews;
using FinanceTracker.Ai.Providers;
using FinanceTracker.Ai.Tools;
using FinanceTracker.Contracts.Reviews;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Infrastructure.Common;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;

namespace FinanceTracker.Ai.Reviews;

/// <inheritdoc cref="IAiReviewSummaryService"/>
/// <param name="currentUser">The signed in user.</param>
/// <param name="aiService">Says whether they've turned AI on.</param>
/// <param name="aiModelService">Gives the model they use.</param>
/// <param name="reviewService">Works out the review.</param>
/// <param name="aiProvider">Runs the model.</param>
/// <param name="answersInProgress">Keeps each user to one answer at a time, summaries and chat together.</param>
public sealed class AiReviewSummaryService(ICurrentUser currentUser, IAiService aiService,
    IAiModelService aiModelService, IReviewService reviewService, IAiProvider aiProvider,
    IAnswersInProgress answersInProgress) : IAiReviewSummaryService
{
    /// <summary>
    /// What the model is told to do with the figures.
    /// </summary>
    /// <param name="currency">The currency amounts are in, e.g. <c>GBP (£)</c>.</param>
    public static string Instructions(string currency) =>
        "You write a short summary of someone's money for them, from the figures in the JSON they send. " +
        "Write 3 or 4 sentences of plain text, with no headings, lists or markdown. Speak to them as \"you\". " +
        "Say how the period went overall, then the one or two things most worth knowing. Use only the figures " +
        $"given and never work out or invent others. Amounts are in {currency}, write them with its symbol. " +
        "Don't give financial advice or tell them what to do.";

    /// <inheritdoc/>
    /// <exception cref="AiTurnedOffException">AI isn't turned on, or the chat is off.</exception>
    /// <exception cref="AiBusyException">The user already has an answer on its way.</exception>
    /// <exception cref="AiProviderUnavailableException">The provider couldn't be reached.</exception>
    public async Task<AiReviewSummary> WriteAsync(WriteReviewSummary write, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(write);
        ArgumentOutOfRangeException.ThrowIfLessThan(write.Month, 0);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(write.Month, 12);

        AiStatus status = await aiService.GetStatusAsync(cancellationToken);

        if (status is not { ChatEnabled: true, OptedIn: true })
        {
            throw new AiTurnedOffException();
        }

        using IDisposable inProgress = answersInProgress.Start(currentUser.UserId);
        AiModel model = await ChooseModelAsync(cancellationToken);
        JsonObject figures = await FiguresAsync(write, cancellationToken);

        List<ChatMessage> messages =
        [
            new(ChatRole.System, Instructions(CurrencyName())),
            new(ChatRole.User, figures.ToJsonString())
        ];

        // Thinking is turned off where it can be, a summary doesn't need it and it would only slow it down
        bool? think = model.CanThink ? false : null;

        using IChatClient chatClient = new ChatClientBuilder(aiProvider.CreateChatClient(model.Name, think))
            .UseOpenTelemetry(NullLoggerFactory.Instance, AiTelemetry.SourceName,
                static openTelemetryChatClient => openTelemetryChatClient.EnableSensitiveData = false)
            .Build();

        ChatResponse response = await chatClient.GetResponseAsync(messages, new ChatOptions(), cancellationToken);

        return new AiReviewSummary { Text = response.Text.Trim(), Model = model.Name };
    }

    /// <summary>
    /// The review's figures, the month's or the year's.
    /// </summary>
    private async Task<JsonObject> FiguresAsync(WriteReviewSummary write, CancellationToken cancellationToken)
    {
        if (write.Month == 0)
        {
            YearInReview year = await reviewService.GetYearAsync(write.Year, write.TaxYear, cancellationToken);

            return ReviewSummaryFigures.Of(year);
        }

        MonthlyReview review = await reviewService.GetMonthAsync(write.Year, write.Month, cancellationToken);

        return ReviewSummaryFigures.Of(review);
    }

    /// <summary>
    /// The user's usual model.
    /// </summary>
    /// <exception cref="AiProviderUnavailableException">The provider couldn't be reached.</exception>
    /// <exception cref="AiTurnedOffException">They have no model to use.</exception>
    private async Task<AiModel> ChooseModelAsync(CancellationToken cancellationToken)
    {
        AiModels models = await aiModelService.GetModelsAsync(cancellationToken);

        if (!models.Reachable)
        {
            throw new AiProviderUnavailableException($"{aiProvider.Kind} couldn't be reached.");
        }

        return models.Models.FirstOrDefault(x => x.Name == models.Current)
               ?? throw new AiTurnedOffException("There's no model to write with.");
    }

    /// <summary>
    /// The currency amounts are in, e.g. <c>GBP (£)</c>, the symbol alone without a region.
    /// </summary>
    private static string CurrencyName()
    {
        if (ToolCurrency.Code is { } code)
        {
            return $"{code} ({ToolCurrency.Symbol})";
        }

        return ToolCurrency.Symbol;
    }
}
