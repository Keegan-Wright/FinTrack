using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using FinanceTracker.Ai.Contracts.Chat;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using OllamaSharp;
using OllamaSharp.Models;

namespace FinanceTracker.Ai.Providers.Ollama;

/// <summary>
/// The install's Ollama server.
/// </summary>
/// <param name="httpClientFactory">Makes the clients that call it.</param>
/// <param name="settings">How much a model reads at once.</param>
/// <param name="logger">Logs when it can't be reached.</param>
public sealed partial class OllamaProvider(IHttpClientFactory httpClientFactory, OllamaSettings settings,
    ILogger<OllamaProvider> logger) : IAiProvider
{
    /// <summary>
    /// The client factory's client for it.
    /// </summary>
    public const string ClientName = "Ollama";

    /// <summary>
    /// What Ollama calls being able to call tools.
    /// </summary>
    private const string ToolsCapability = "tools";

    /// <summary>
    /// What Ollama calls being able to think before answering.
    /// </summary>
    private const string ThinkingCapability = "thinking";

    /// <summary>
    /// What Ollama calls being able to see images.
    /// </summary>
    private const string VisionCapability = "vision";

    /// <summary>
    /// How long to wait for anything but an answer, so a page never hangs on a server that's down.
    /// </summary>
    private static readonly TimeSpan LookupTimeout = TimeSpan.FromSeconds(5);

    /// <inheritdoc/>
    public AiProviderKind Kind => AiProviderKind.Ollama;

    /// <inheritdoc/>
    public int ContextLength => settings.ContextLength;

    /// <inheritdoc/>
    public Task<IReadOnlyList<AiProviderModel>> GetModelsAsync(CancellationToken cancellationToken) =>
        LookUpAsync<IReadOnlyList<AiProviderModel>>(async (client, timeout) =>
        {
            IEnumerable<Model> models = await client.ListLocalModelsAsync(timeout);
            return models
                .Select(static x => new AiProviderModel(x.Name, x.Details?.ParameterSize, x.Size))
                .OrderBy(static x => x.Name, StringComparer.Ordinal)
                .ToList();
        }, cancellationToken);

    /// <inheritdoc/>
    public Task<AiModelAbilities> GetAbilitiesAsync(string model, CancellationToken cancellationToken) =>
        LookUpAsync(async (client, timeout) =>
        {
            try
            {
                ShowModelResponse details = await client.ShowModelAsync(new ShowModelRequest { Model = model },
                    timeout);
                return new AiModelAbilities(details.Capabilities?.Contains(ToolsCapability) == true,
                    details.Capabilities?.Contains(ThinkingCapability) == true
                    && !AlwaysThinks(details.Template),
                    details.Capabilities?.Contains(VisionCapability) == true);
            }
            catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
            {
                return AiModelAbilities.None;
            }
        }, cancellationToken);

    /// <inheritdoc/>
    public IChatClient CreateChatClient(string model, bool? think)
    {
        ChatClientBuilder builder = new ChatClientBuilder((IChatClient)CreateClient(model))
            .ConfigureOptions(options => AddSettings(options, think));

        if (think == false)
        {
            // Told not to think, Ollama leaves any thinking in the answer
            builder.Use(static client => new LeakedThinkingFilter(client));
        }

        return builder.Build();
    }

    /// <inheritdoc/>
    public AiFailure FailureOf(Exception exception)
    {
        if (exception is HttpRequestException { StatusCode: HttpStatusCode.NotFound })
        {
            return AiFailure.ModelMissing;
        }

        // A timeout is cancelled too, and a server that goes away part way through fails the read
        if (exception is HttpRequestException { StatusCode: null } or OperationCanceledException or IOException)
        {
            return AiFailure.Unavailable;
        }

        return AiFailure.Other;
    }

    /// <summary>
    /// Adds what every request goes with.
    /// </summary>
    /// <param name="options">The request's options.</param>
    /// <param name="think">Whether the model thinks before it answers, null for one that can't.</param>
    private void AddSettings(ChatOptions options, bool? think)
    {
        options.AddOllamaOption(OllamaOption.NumCtx, settings.ContextLength);

        if (think is { } value)
        {
            options.AddOllamaOption(OllamaOption.Think, value);
        }
    }

    /// <summary>
    /// Whether a model thinks whatever it's told. Its template starts the thinking itself, without looking at what was
    /// asked for.
    /// </summary>
    /// <param name="template">The model's template.</param>
    private static bool AlwaysThinks(string? template) =>
        template?.Contains(LeakedThinkingFilter.Start, StringComparison.Ordinal) == true
        && !ThinkAskedForRegex().IsMatch(template);

    /// <summary>
    /// Where a template looks at whether to think, rather than at the thinking in an earlier message.
    /// Ollama's own templates and Jinja ones name it differently.
    /// </summary>
    [GeneratedRegex(@"\.Think\b|\benable_thinking\b")]
    private static partial Regex ThinkAskedForRegex();

    /// <summary>
    /// Asks the server something quick.
    /// </summary>
    /// <typeparam name="T">What it answers.</typeparam>
    /// <param name="ask">Asks it.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="AiProviderUnavailableException">It couldn't be reached.</exception>
    private async Task<T> LookUpAsync<T>(Func<OllamaApiClient, CancellationToken, Task<T>> ask,
        CancellationToken cancellationToken)
    {
        if (settings.Endpoint is null)
        {
            throw new AiProviderUnavailableException($"{OllamaSettings.EndpointVariable} isn't set.");
        }

        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(LookupTimeout);
        using OllamaApiClient client = CreateClient(model: string.Empty);

        try
        {
            return await ask(client, timeout.Token);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested && IsUnavailable(ex))
        {
            logger.LogOllamaUnavailable(ex);
            throw new AiProviderUnavailableException("Ollama couldn't be reached.", ex);
        }
    }

    /// <summary>
    /// Whether a failure is the server being down, slow or answering with something else.
    /// </summary>
    /// <param name="exception">The failure.</param>
    private static bool IsUnavailable(Exception exception) =>
        exception is HttpRequestException or OperationCanceledException or JsonException;

    /// <summary>
    /// Ollama's own client, over the factory's.
    /// </summary>
    /// <param name="model">The model to talk to, empty for none.</param>
    private OllamaApiClient CreateClient(string model) =>
        new(httpClientFactory.CreateClient(ClientName), model);
}
