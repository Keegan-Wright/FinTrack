using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;

namespace FinanceTracker.Ai.Providers.Ollama;

/// <summary>
/// Drops thinking a model leaves in its answer. Text is held back until the thinking ends or the model finishes, so
/// none of it is ever passed on.
/// </summary>
/// <param name="innerClient">The model's client.</param>
internal sealed class LeakedThinkingFilter(IChatClient innerClient) : DelegatingChatClient(innerClient)
{
    /// <summary>
    /// What thinking starts with.
    /// </summary>
    public const string Start = "<think>";

    /// <summary>
    /// What thinking ends with. Its start is often in the prompt rather than the answer.
    /// </summary>
    private const string End = "</think>";

    /// <inheritdoc/>
    public override async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages,
        ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        List<ChatResponseUpdate> updates = [];

        await foreach (ChatResponseUpdate update in GetStreamingResponseAsync(messages, options, cancellationToken))
        {
            updates.Add(update);
        }

        return updates.ToChatResponse();
    }

    /// <inheritdoc/>
    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        string held = string.Empty;
        bool isThinkingOver = false;
        string? messageId = null;

        await foreach (ChatResponseUpdate update in base.GetStreamingResponseAsync(messages, options,
                           cancellationToken))
        {
            messageId = update.MessageId ?? messageId;

            if (!isThinkingOver)
            {
                held += update.Text;
                int end = held.LastIndexOf(End, StringComparison.Ordinal);
                isThinkingOver = end >= 0;
                string rest = isThinkingOver ? held[(end + End.Length)..].TrimStart() : string.Empty;
                ReplaceText(update, rest);
            }

            yield return update;
        }

        // Stopped part way, what's held may be thinking. Some clients end quietly rather than throwing
        if (!isThinkingOver && held.Length > 0 && !cancellationToken.IsCancellationRequested)
        {
            yield return new ChatResponseUpdate(ChatRole.Assistant, WithoutUnfinishedThinking(held))
            {
                MessageId = messageId
            };
        }
    }

    /// <summary>
    /// The text up to any thinking that never ended.
    /// </summary>
    /// <param name="text">The text.</param>
    private static string WithoutUnfinishedThinking(string text)
    {
        int start = text.IndexOf(Start, StringComparison.Ordinal);

        return start < 0 ? text : text[..start];
    }

    /// <summary>
    /// Puts other text in place of an update's own.
    /// </summary>
    /// <param name="update">The update.</param>
    /// <param name="text">The text, empty for none.</param>
    private static void ReplaceText(ChatResponseUpdate update, string text)
    {
        update.Contents = update.Contents.Where(static x => x is not TextContent).ToList();

        if (text.Length > 0)
        {
            update.Contents.Insert(0, new TextContent(text));
        }
    }
}
