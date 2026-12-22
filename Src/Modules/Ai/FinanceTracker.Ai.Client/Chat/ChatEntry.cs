using System.Text;
using FinanceTracker.Ai.Contracts.Chat;

namespace FinanceTracker.Ai.Client.Chat;

/// <summary>
/// A question on the page and its answer, growing while it arrives.
/// </summary>
public sealed class ChatEntry
{
    private readonly StringBuilder _text = new();
    private readonly List<AiSource> _sources = [];
    private readonly List<string> _refusals = [];

    /// <summary>
    /// What was asked.
    /// </summary>
    public required string Question { get; init; }

    /// <summary>
    /// When it was asked, in UTC.
    /// </summary>
    public DateTime AskedAt { get; init; }

    /// <summary>
    /// Whether the answer is still arriving.
    /// </summary>
    public bool Answering { get; private set; }

    /// <summary>
    /// What the model is looking up, null when it isn't.
    /// </summary>
    public string? LookingUp { get; private set; }

    /// <summary>
    /// As much of the answer as has arrived.
    /// </summary>
    public string Text => _text.ToString();

    /// <summary>
    /// What it's worked out from.
    /// </summary>
    public IReadOnlyList<AiSource> Sources => _sources;

    /// <summary>
    /// The lookups refused for something the user doesn't have, in words.
    /// </summary>
    public IReadOnlyList<string> Refusals => _refusals;

    /// <summary>
    /// Who the model runs on, null until it's been asked.
    /// </summary>
    public string? Provider { get; private set; }

    /// <summary>
    /// The model, null until it's been asked.
    /// </summary>
    public string? Model { get; private set; }

    /// <summary>
    /// How the answer ended, null while it's arriving or when it never came.
    /// </summary>
    public AiAnswerState? State { get; private set; }

    /// <summary>
    /// Why it failed, when it did and it's known.
    /// </summary>
    public AiFailure? Failure { get; private set; }

    /// <summary>
    /// How long the answer took and how much the model read and wrote, null until it's known.
    /// </summary>
    public AiAnswerStats? Stats { get; private set; }

    /// <summary>
    /// The amounts in the answer and whether they're in the data the model was given.
    /// </summary>
    public IReadOnlyList<AiAmountCheck> Checks { get; private set; } = [];

    /// <summary>
    /// A question being asked now.
    /// </summary>
    /// <param name="question">The question.</param>
    /// <param name="askedAt">Now, in UTC.</param>
    public static ChatEntry Ask(string question, DateTime askedAt) =>
        new() { Question = question, AskedAt = askedAt, Answering = true };

    /// <summary>
    /// A question asked before.
    /// </summary>
    /// <param name="exchange">The question and its answer.</param>
    public static ChatEntry From(AiExchange exchange)
    {
        ChatEntry entry = new() { Question = exchange.Question, AskedAt = exchange.AskedAt };

        if (exchange.Answer is { } answer)
        {
            entry._text.Append(answer.Text);
            entry._sources.AddRange(answer.Sources);
            entry._refusals.AddRange(answer.Refusals);
            entry.Provider = answer.Provider;
            entry.Model = answer.Model;
            entry.State = answer.State;
            entry.Stats = answer.Stats;
            entry.Checks = answer.Checks;
        }

        return entry;
    }

    /// <summary>
    /// Takes in a step of the answer.
    /// </summary>
    /// <param name="update">The step.</param>
    public void Apply(AiChatUpdate update)
    {
        switch (update.Kind)
        {
            case AiChatUpdateKind.Started:
                Provider = update.Provider;
                Model = update.Model;
                break;
            case AiChatUpdateKind.LookingUp:
                LookingUp = update.LookingUp;
                break;
            case AiChatUpdateKind.Source when update.Source is { } source:
                _sources.Add(source);
                break;
            case AiChatUpdateKind.Refused when update.Refused is { } refused:
                _refusals.Add(refused);
                break;
            case AiChatUpdateKind.Text:
                LookingUp = null;
                _text.Append(update.Text);
                break;
            case AiChatUpdateKind.Finished:
                Stats = update.Stats;
                Checks = update.Checks;
                End(update.State ?? AiAnswerState.Failed, update.Failure);
                break;
        }
    }

    /// <summary>
    /// Ends the answer.
    /// </summary>
    /// <param name="state">How it ended.</param>
    /// <param name="failure">Why it failed, when it did and it's known.</param>
    public void End(AiAnswerState state, AiFailure? failure = null)
    {
        Answering = false;
        LookingUp = null;
        State = state;
        Failure = failure;
    }
}
