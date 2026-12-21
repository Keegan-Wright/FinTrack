using FinanceTracker.Ai.Contracts.Chat;

namespace FinanceTracker.Tests.Integration.Ai.Evaluation;

/// <summary>
/// Asks models the questions, each in a new chat so one answer can't lead to the next, with its follow ups in the same
/// one.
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
    /// How long the app is given to stop an answer that took too long.
    /// </summary>
    private static readonly TimeSpan StoppingTime = TimeSpan.FromSeconds(10);

    private bool _timedOut;

    /// <summary>
    /// Asks every model every question, a model at a time so each loads once, giving each answer as it's scored.
    /// </summary>
    public async IAsyncEnumerable<EvaluationResult> RunAsync(IReadOnlyList<string> models,
        IReadOnlyList<EvaluationQuestion> questions, int repeats)
    {
        foreach (string model in models)
        {
            // Not scored, it takes the time to load the model
            await AskAsync(model, "What can you help with?", conversation: null);

            for (int i = 0; i < repeats; i++)
            {
                foreach (EvaluationQuestion question in questions)
                {
                    await foreach (EvaluationResult result in AskWithFollowUpsAsync(model, question))
                    {
                        yield return result;
                    }
                }
            }
        }
    }

    /// <summary>
    /// Asks a question in a new chat, then its follow ups, giving each answer as it's scored.
    /// </summary>
    private async IAsyncEnumerable<EvaluationResult> AskWithFollowUpsAsync(string model, EvaluationQuestion question)
    {
        Guid? conversation = null;
        List<string> earlier = [];

        foreach (EvaluationQuestion asked in (EvaluationQuestion[])[question, .. question.FollowUps])
        {
            bool ledTo = earlier.Count == 0 || conversation is not null;
            AiAnswer answer = Failed(model);

            if (ledTo)
            {
                (answer, conversation) = await AskAsync(model, asked.Text, conversation);
            }

            yield return new EvaluationResult(model, asked, EvaluationScorer.Score(asked, answer, earlier), answer);
            earlier.Add(asked.Text);
            earlier.Add(answer.Text);
        }
    }

    /// <summary>
    /// Asks a question, in a new chat when there's none to carry on.
    /// </summary>
    /// <returns>The answer, and the chat it's in, null when it never started.</returns>
    private async Task<(AiAnswer Answer, Guid? Conversation)> AskAsync(string model, string question,
        Guid? conversation)
    {
        using CancellationTokenSource timeout = new(AnswerTimeout);

        try
        {
            await WaitForEarlierAnswerAsync(timeout.Token);
            AskAi ask = new() { ConversationId = conversation, Question = question, Model = model, Think = think };

            await foreach (AiChatUpdate update in chat.AskAsync(ask, timeout.Token))
            {
                conversation ??= update.Conversation?.Id;
            }
        }
        catch (OperationCanceledException)
        {
            // Its follow ups would lean on an answer that never came
            _timedOut = true;

            return (Failed(model), null);
        }

        if (conversation is not { } id)
        {
            return (Failed(model), null);
        }

        AiConversation? saved = await conversations.GetConversationAsync(id, CancellationToken.None);

        return (saved?.Exchanges[^1].Answer ?? Failed(model), conversation);
    }

    /// <summary>
    /// Gives the app a moment to stop an answer that took too long, as a user has one at a time.
    /// </summary>
    private async Task WaitForEarlierAnswerAsync(CancellationToken cancellationToken)
    {
        if (_timedOut)
        {
            await Task.Delay(StoppingTime, cancellationToken);
            _timedOut = false;
        }
    }

    private static AiAnswer Failed(string model) =>
        new() { Provider = "Ollama", Model = model, State = AiAnswerState.Failed };
}
