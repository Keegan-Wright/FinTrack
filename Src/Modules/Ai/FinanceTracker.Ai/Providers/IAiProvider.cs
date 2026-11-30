using FinanceTracker.Ai.Contracts.Chat;
using Microsoft.Extensions.AI;

namespace FinanceTracker.Ai.Providers;

/// <summary>
/// A service models run on.
/// </summary>
public interface IAiProvider
{
    /// <summary>
    /// Which kind it is.
    /// </summary>
    AiProviderKind Kind { get; }

    /// <summary>
    /// How many tokens its models read at once.
    /// </summary>
    int ContextLength { get; }

    /// <summary>
    /// The models it has.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="AiProviderUnavailableException">It couldn't be reached.</exception>
    Task<IReadOnlyList<AiProviderModel>> GetModelsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// What a model can do, nothing for one it doesn't have.
    /// </summary>
    /// <param name="model">The model's name.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="AiProviderUnavailableException">It couldn't be reached.</exception>
    Task<AiModelAbilities> GetAbilitiesAsync(string model, CancellationToken cancellationToken);

    /// <summary>
    /// A client for talking to a model, set up with whatever the provider needs on every request.
    /// </summary>
    /// <param name="model">The model's name.</param>
    /// <param name="think">Whether it thinks before it answers, null for one that can't be told.</param>
    IChatClient CreateChatClient(string model, bool? think);

    /// <summary>
    /// Why talking to a model failed.
    /// </summary>
    /// <param name="exception">What was thrown.</param>
    AiFailure FailureOf(Exception exception);
}
