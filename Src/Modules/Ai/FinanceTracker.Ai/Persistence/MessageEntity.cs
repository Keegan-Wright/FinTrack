using FinanceTracker.Ai.Contracts.Chat;
using FinanceTracker.Ai.Providers;

namespace FinanceTracker.Ai.Persistence;

/// <summary>
/// One message of a conversation, a question, part of an answer, a tool call or a tool's result. Its place is part of
/// its key, so its tag covers where it belongs.
/// </summary>
public class MessageEntity
{
    /// <summary>
    /// The user.
    /// </summary>
    public Guid UserId { get; init; }

    /// <summary>
    /// The conversation.
    /// </summary>
    public Guid ConversationId { get; init; }

    /// <summary>
    /// Its place in the conversation, from 0.
    /// </summary>
    public int Position { get; init; }

    /// <summary>
    /// The message as JSON, the same whichever provider it came from, see
    /// <see cref="FinanceTracker.Ai.Chat.MessageJson"/>.
    /// </summary>
    public required string Content { get; init; }

    /// <summary>
    /// When it was said, in UTC.
    /// </summary>
    public DateTime SaidAt { get; init; }

    /// <summary>
    /// Who the model runs on, on an answer's last message only.
    /// </summary>
    public AiProviderKind? Provider { get; init; }

    /// <summary>
    /// The model, on an answer's last message only.
    /// </summary>
    public string? Model { get; init; }

    /// <summary>
    /// How the answer ended, on its last message only.
    /// </summary>
    public AiAnswerState? State { get; init; }

    /// <summary>
    /// How long the answer took in milliseconds, on its last message only.
    /// </summary>
    public long? DurationMilliseconds { get; init; }

    /// <summary>
    /// The tokens the model read for the answer, on its last message only, null when the provider didn't say.
    /// </summary>
    public long? TokensRead { get; init; }

    /// <summary>
    /// The tokens the model wrote for the answer, on its last message only, null when the provider didn't say.
    /// </summary>
    public long? TokensWritten { get; init; }
}
