using FinanceTracker.Ai.Chat;
using FinanceTracker.Ai.Contracts;
using FinanceTracker.Ai.Contracts.Chat;
using FinanceTracker.Ai.Providers;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Common.Documents;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace FinanceTracker.Ai.Receipts;

/// <inheritdoc cref="IReceiptReader"/>
/// <param name="currentUser">Who the work runs as.</param>
/// <param name="aiService">Says whether they've turned AI on.</param>
/// <param name="aiModelService">Gives the model they use.</param>
/// <param name="receiptTextStore">Gives the receipts and keeps their text.</param>
/// <param name="aiProvider">Runs the model.</param>
/// <param name="answersInProgress">Keeps each user to one model at work at a time, reading and chat together.</param>
/// <param name="logger">Logs what couldn't be read, never what was.</param>
public sealed class ReceiptReader(ICurrentUser currentUser, IAiService aiService, IAiModelService aiModelService,
    IReceiptTextStore receiptTextStore, IAiProvider aiProvider, IAnswersInProgress answersInProgress,
    ILogger<ReceiptReader> logger) : IReceiptReader
{
    /// <summary>
    /// What the model answers when there's nothing to read.
    /// </summary>
    public const string NoText = "NO TEXT";

    /// <summary>
    /// The longest a model is given for one receipt, so one that never answers doesn't hold up the rest.
    /// </summary>
    public static readonly TimeSpan ReadTimeout = TimeSpan.FromMinutes(5);

    /// <summary>
    /// What the model is told to do with the photo.
    /// </summary>
    public const string Instructions =
        "You read receipts from photos. Write out the text on the receipt as plain text, line by line in the order " +
        "it's printed, e.g. the shop, the date, each item with its price, the total and how it was paid. Copy what's " +
        "printed exactly, without explaining, adding or working anything out, and without markdown. If you can't " +
        $"read any text, answer with only {NoText}.";

    private const string Pdf = "application/pdf";

    /// <summary>
    /// The photos a model can see. HEIC isn't one of them.
    /// </summary>
    private static readonly string[] Photos = ["image/jpeg", "image/png", "image/webp"];

    /// <inheritdoc/>
    public async Task<int> ReadUnreadAsync(CancellationToken cancellationToken)
    {
        AiStatus status = await aiService.GetStatusAsync(cancellationToken);

        if (status is not { ChatEnabled: true, OptedIn: true })
        {
            return 0;
        }

        List<UnreadReceipt> receipts = await receiptTextStore.GetUnreadReceiptsAsync(cancellationToken);

        if (receipts.Count == 0)
        {
            return 0;
        }

        AiModel? model = null;

        if (receipts.Exists(static x => Photos.Contains(x.ContentType)))
        {
            model = await ModelThatCanSeeAsync(cancellationToken);
        }

        int read = 0;

        foreach (UnreadReceipt receipt in receipts)
        {
            if (await ReadAsync(receipt, model, cancellationToken))
            {
                read++;
            }
        }

        return read;
    }

    /// <summary>
    /// Reads one receipt and keeps what it says. A photo is left for later when there's no model that can see it.
    /// </summary>
    /// <param name="receipt">The receipt.</param>
    /// <param name="model">The user's model when it can see images, null when it can't.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Whether it was read.</returns>
    private async Task<bool> ReadAsync(UnreadReceipt receipt, AiModel? model, CancellationToken cancellationToken)
    {
        bool isPhoto = Photos.Contains(receipt.ContentType);

        if (isPhoto && model is null)
        {
            return false;
        }

        // Gone or changed since it was listed
        if (await receiptTextStore.ReadFileAsync(receipt.Id, cancellationToken) is not { } content)
        {
            return false;
        }

        string? text = null;

        if (receipt.ContentType == Pdf)
        {
            text = PdfText.Of(content);
        }
        else if (isPhoto && model is not null)
        {
            text = await AskModelAsync(model, content, receipt.ContentType, cancellationToken);
        }

        // Anything else, e.g. a HEIC photo, can't be read, so it's kept as read without text and not tried again
        await receiptTextStore.SaveTextAsync(receipt.Id, text, cancellationToken);

        return true;
    }

    /// <summary>
    /// Asks the model what the photo says.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="content">The photo.</param>
    /// <param name="contentType">Its media type.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>What it says, null when there's nothing to read or the model failed on it.</returns>
    /// <exception cref="AiBusyException">The user has an answer on its way.</exception>
    /// <exception cref="AiProviderUnavailableException">The AI server couldn't be reached, or no longer has the
    /// model.</exception>
    private async Task<string?> AskModelAsync(AiModel model, byte[] content, string contentType,
        CancellationToken cancellationToken)
    {
        using IDisposable inProgress = answersInProgress.Start(currentUser.UserId);

        List<ChatMessage> messages =
        [
            new(ChatRole.System, Instructions),
            new(ChatRole.User, [new TextContent("Read this receipt."), new DataContent(content, contentType)])
        ];

        // Thinking is turned off where it can be, copying out text doesn't need it
        bool? think = model.CanThink ? false : null;

        using IChatClient chatClient = new ChatClientBuilder(aiProvider.CreateChatClient(model.Name, think))
            .UseOpenTelemetry(NullLoggerFactory.Instance, AiTelemetry.SourceName,
                static openTelemetryChatClient => openTelemetryChatClient.EnableSensitiveData = false)
            .Build();

        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(ReadTimeout);

        try
        {
            ChatResponse response = await chatClient.GetResponseAsync(messages, new ChatOptions(), timeout.Token);

            return TextOf(response.Text);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // Too long, it's kept as read without text rather than tried again every time
            logger.LogReceiptNotRead(model.Name, AiFailure.Other, nameof(TimeoutException));

            return null;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested && ex is not AiBusyException)
        {
            AiFailure failure = aiProvider.FailureOf(ex);
            logger.LogReceiptNotRead(model.Name, failure, ex.GetType().Name);

            if (failure is AiFailure.Unavailable or AiFailure.ModelMissing)
            {
                throw new AiProviderUnavailableException($"{model.Name} couldn't read receipts.", ex);
            }

            return null;
        }
    }

    /// <summary>
    /// The user's model, when it can see images.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="AiProviderUnavailableException">The AI server couldn't be reached.</exception>
    private async Task<AiModel?> ModelThatCanSeeAsync(CancellationToken cancellationToken)
    {
        AiModels models = await aiModelService.GetModelsAsync(cancellationToken);

        if (!models.Reachable)
        {
            throw new AiProviderUnavailableException($"{aiProvider.Kind} couldn't be reached.");
        }

        AiModel? model = models.Models.FirstOrDefault(x => x.Name == models.Current);

        if (model is not { CanSeeImages: true })
        {
            return null;
        }

        return model;
    }

    /// <summary>
    /// What the model wrote, null when it said there was nothing to read.
    /// </summary>
    /// <param name="answer">What it wrote.</param>
    private static string? TextOf(string answer)
    {
        string text = answer.Trim();

        if (text.Length == 0 || text.Equals(NoText, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return text;
    }
}
