namespace FinanceTracker.Ai.Contracts.Chat;

/// <summary>
/// One step of an answer as it arrives. <see cref="Kind"/> says which of the rest it holds.
/// </summary>
public sealed class AiChatUpdate
{
    /// <summary>
    /// What it says.
    /// </summary>
    public AiChatUpdateKind Kind { get; init; }

    /// <summary>
    /// The conversation, when it's started.
    /// </summary>
    public AiConversationSummary? Conversation { get; init; }

    /// <summary>
    /// Who the model runs on, when it's started.
    /// </summary>
    public string? Provider { get; init; }

    /// <summary>
    /// The model asked, when it's started.
    /// </summary>
    public string? Model { get; init; }

    /// <summary>
    /// What's being looked up.
    /// </summary>
    public string? LookingUp { get; init; }

    /// <summary>
    /// Something the answer is worked out from.
    /// </summary>
    public AiSource? Source { get; init; }

    /// <summary>
    /// The lookup that was refused, in words.
    /// </summary>
    public string? Refused { get; init; }

    /// <summary>
    /// More of the answer.
    /// </summary>
    public string? Text { get; init; }

    /// <summary>
    /// How the answer ended.
    /// </summary>
    public AiAnswerState? State { get; init; }

    /// <summary>
    /// Why it failed, when it did.
    /// </summary>
    public AiFailure? Failure { get; init; }

    /// <summary>
    /// How long the answer took and how much the model read and wrote, when it's ended.
    /// </summary>
    public AiAnswerStats? Stats { get; init; }

    /// <summary>
    /// The amounts in the answer and whether they're in the data the model was given, when it's ended.
    /// </summary>
    public IReadOnlyList<AiAmountCheck> Checks { get; init; } = [];
}
