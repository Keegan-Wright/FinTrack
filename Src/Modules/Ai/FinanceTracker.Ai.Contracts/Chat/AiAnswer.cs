namespace FinanceTracker.Ai.Contracts.Chat;

/// <summary>
/// An answer in a conversation.
/// </summary>
public sealed class AiAnswer
{
    /// <summary>
    /// The answer, as much of it as arrived.
    /// </summary>
    public string Text { get; init; } = string.Empty;

    /// <summary>
    /// How it ended.
    /// </summary>
    public AiAnswerState State { get; init; }

    /// <summary>
    /// Who the model runs on, e.g. <c>Ollama</c>.
    /// </summary>
    public required string Provider { get; init; }

    /// <summary>
    /// The model, e.g. <c>qwen3:8b</c>.
    /// </summary>
    public required string Model { get; init; }

    /// <summary>
    /// How long it took and how much the model read and wrote, null for one answered before this was kept.
    /// </summary>
    public AiAnswerStats? Stats { get; init; }

    /// <summary>
    /// What it was worked out from.
    /// </summary>
    public IReadOnlyList<AiSource> Sources { get; init; } = [];

    /// <summary>
    /// The lookups refused for something the user doesn't have, in words.
    /// </summary>
    public IReadOnlyList<string> Refusals { get; init; } = [];

    /// <summary>
    /// The amounts in the answer and whether they're in the data the model was given.
    /// </summary>
    public IReadOnlyList<AiAmountCheck> Checks { get; init; } = [];
}
