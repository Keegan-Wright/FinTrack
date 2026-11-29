using FinanceTracker.Ai.Providers;
using Microsoft.Extensions.AI;

namespace FinanceTracker.Tests.Unit.Ai;

/// <summary>
/// A provider with the models a test gives it.
/// </summary>
public sealed class FakeAiProvider : IAiProvider
{
    private readonly Dictionary<string, bool> _models = [];

    public AiProviderKind Kind => AiProviderKind.Ollama;

    /// <summary>
    /// Whether it can't be reached.
    /// </summary>
    public bool Down { get; set; }

    public void Install(string model, bool tools = true) => _models[model] = tools;

    public void Remove(string model) => _models.Remove(model);

    public Task<IReadOnlyList<AiProviderModel>> GetModelsAsync(CancellationToken cancellationToken)
    {
        ThrowWhenDown();
        return Task.FromResult<IReadOnlyList<AiProviderModel>>(_models.Keys
            .Order(StringComparer.Ordinal)
            .Select(static x => new AiProviderModel(x, "8B", 5_000_000_000))
            .ToList());
    }

    public Task<bool> CanUseToolsAsync(string model, CancellationToken cancellationToken)
    {
        ThrowWhenDown();
        return Task.FromResult(_models.GetValueOrDefault(model));
    }

    public IChatClient CreateChatClient(string model) => throw new NotSupportedException();

    private void ThrowWhenDown()
    {
        if (Down)
        {
            throw new AiProviderUnavailableException("Down");
        }
    }
}
