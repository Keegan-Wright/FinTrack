using FinanceTracker.Ai.Contracts.Chat;
using FinanceTracker.Ai.Providers;
using Microsoft.Extensions.AI;

namespace FinanceTracker.Tests.Unit.Ai;

/// <summary>
/// A provider with the models a test gives it.
/// </summary>
public sealed class FakeAiProvider : IAiProvider
{
    private readonly Dictionary<string, AiModelAbilities> _models = [];

    public AiProviderKind Kind => AiProviderKind.Ollama;

    /// <summary>
    /// Whether it can't be reached.
    /// </summary>
    public bool Down { get; set; }

    public void Install(string model, bool tools = true, bool thinking = false, bool vision = false) =>
        _models[model] = new AiModelAbilities(tools, thinking, vision);

    public void Remove(string model) => _models.Remove(model);

    public Task<IReadOnlyList<AiProviderModel>> GetModelsAsync(CancellationToken cancellationToken)
    {
        ThrowWhenDown();

        return Task.FromResult<IReadOnlyList<AiProviderModel>>(_models.Keys
            .Order(StringComparer.Ordinal)
            .Select(static x => new AiProviderModel(x, "8B", 5_000_000_000))
            .ToList());
    }

    public Task<AiModelAbilities> GetAbilitiesAsync(string model, CancellationToken cancellationToken)
    {
        ThrowWhenDown();

        return Task.FromResult(_models.GetValueOrDefault(model, AiModelAbilities.None));
    }

    /// <summary>
    /// Answers as the models, set by tests that ask one.
    /// </summary>
    public IChatClient? Client { get; set; }

    public int ContextLength { get; set; } = 16384;

    /// <summary>
    /// Whether the model last asked was told to think, null when it wasn't told either way.
    /// </summary>
    public bool? ToldToThink { get; private set; }

    public IChatClient CreateChatClient(string model, bool? think)
    {
        ToldToThink = think;

        return Client ?? throw new NotSupportedException();
    }

    public AiFailure FailureOf(Exception exception) =>
        exception is HttpRequestException ? AiFailure.Unavailable : AiFailure.Other;

    private void ThrowWhenDown()
    {
        if (Down)
        {
            throw new AiProviderUnavailableException("Down");
        }
    }
}
