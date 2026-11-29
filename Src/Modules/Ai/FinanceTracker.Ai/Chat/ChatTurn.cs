using FinanceTracker.Ai.Contracts.Chat;
using FinanceTracker.Ai.Persistence;
using Microsoft.Extensions.AI;

namespace FinanceTracker.Ai.Chat;

/// <summary>
/// A question and everything up to the next one, read from a conversation's messages.
/// </summary>
public sealed class ChatTurn
{
    private readonly List<ChatMessage> _answer = [];

    private MessageEntity? _last;

    /// <summary>
    /// The question.
    /// </summary>
    public required ChatMessage Question { get; init; }

    /// <summary>
    /// When it was asked, in UTC.
    /// </summary>
    public DateTime AskedAt { get; init; }

    /// <summary>
    /// The answer's messages, tool calls and results among them.
    /// </summary>
    public IReadOnlyList<ChatMessage> AnswerMessages => _answer;

    /// <summary>
    /// The answer, without its tool calls and results.
    /// </summary>
    public string AnswerText => string.Join("\n\n", _answer
        .Where(static x => x.Role == ChatRole.Assistant && !string.IsNullOrWhiteSpace(x.Text))
        .Select(static x => x.Text));

    /// <summary>
    /// How the answer ended, null when it never did.
    /// </summary>
    public AiAnswerState? State => _last?.State;

    /// <summary>
    /// A conversation's turns, oldest first.
    /// </summary>
    /// <param name="messages">The conversation's messages, in order.</param>
    public static List<ChatTurn> From(IEnumerable<MessageEntity> messages)
    {
        List<ChatTurn> turns = [];
        foreach (MessageEntity entity in messages)
        {
            ChatMessage message = MessageJson.Read(entity.Content);
            if (message.Role == ChatRole.User)
            {
                turns.Add(new ChatTurn { Question = message, AskedAt = entity.SaidAt });
                continue;
            }

            if (turns.Count > 0)
            {
                turns[^1]._answer.Add(message);
                turns[^1]._last = entity;
            }
        }

        return turns;
    }

    /// <summary>
    /// The turn as the user sees it.
    /// </summary>
    public AiExchange ToExchange() => new()
    {
        Question = Question.Text,
        AskedAt = AskedAt,
        Answer = ToAnswer()
    };

    /// <summary>
    /// The answer as the user sees it, null when there isn't one.
    /// </summary>
    private AiAnswer? ToAnswer()
    {
        if (_last is not { State: { } state, Provider: { } provider, Model: { } model })
        {
            return null;
        }

        SourceFinder sources = new();
        return new AiAnswer
        {
            Text = AnswerText,
            State = state,
            Provider = provider.ToString(),
            Model = model,
            Sources = _answer.SelectMany(static x => x.Contents).Select(sources.Find).OfType<AiSource>().ToList()
        };
    }
}
