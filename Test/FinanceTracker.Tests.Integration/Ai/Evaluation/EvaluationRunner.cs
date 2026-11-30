#if FINTRACK_AI
using FinanceTracker.Ai.Contracts.Chat;

namespace FinanceTracker.Tests.Integration.Ai.Evaluation;

/// <summary>
/// Asks models the questions, each in a new chat so one answer can't lead to the next.
/// </summary>
/// <param name="chat">Asks them as the user.</param>
/// <param name="conversations">Gives the answers back as they were saved.</param>
/// <param name="think">Whether models that can think do so before they answer.</param>
public sealed class EvaluationRunner(IAiChatService chat, IAiConversationService conversations, bool think)
{
    /// <summary>
    /// How long an answer may take before it counts as failed.
    /// </summary>
    private static readonly TimeSpan AnswerTimeout = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Asks every model every question, a model at a time so each loads once, giving each answer as it's scored.
    /// </summary>
    public async IAsyncEnumerable<EvaluationResult> RunAsync(IReadOnlyList<string> models,
        IReadOnlyList<EvaluationQuestion> questions, int repeats)
    {
        foreach (string model in models)
        {
            // Not scored, it takes the time to load the model
            await AskAsync(model, "What can you help with?");
            for (int i = 0; i < repeats; i++)
            {
                foreach (EvaluationQuestion question in questions)
                {
                    AiAnswer answer = await AskAsync(model, question.Text);
                    yield return new EvaluationResult(model, question, EvaluationScorer.Score(question, answer),
                        answer);
                }
            }
        }
    }

    private async Task<AiAnswer> AskAsync(string model, string question)
    {
        using CancellationTokenSource timeout = new(AnswerTimeout);
        Guid? conversation = null;
        try
        {
            AskAi ask = new() { Question = question, Model = model, Think = think };
            await foreach (AiChatUpdate update in chat.AskAsync(ask, timeout.Token))
            {
                conversation ??= update.Conversation?.Id;
            }
        }
        catch (OperationCanceledException)
        {
            return Failed(model);
        }

        AiConversation? saved =
            await conversations.GetConversationAsync(conversation!.Value, CancellationToken.None);
        return saved?.Exchanges.Single().Answer ?? Failed(model);
    }

    private static AiAnswer Failed(string model) =>
        new() { Provider = "Ollama", Model = model, State = AiAnswerState.Failed };
}
#endif
