using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;

namespace FinanceTracker.Tests.Unit.Ai;

/// <summary>
/// A model that streams what it's handed, one round at a time, and keeps what it was sent. An exception in a round is
/// thrown when it's reached.
/// </summary>
public sealed class StreamingChatClient(params object[][] rounds) : IChatClient
{
    private readonly Queue<object[]> _rounds = new(rounds);

    /// <summary>
    /// The messages of each round.
    /// </summary>
    public List<List<ChatMessage>> Requests { get; } = [];

    /// <summary>
    /// The tools of each round.
    /// </summary>
    public List<int> ToolCounts { get; } = [];

    /// <summary>
    /// Run before each thing streamed.
    /// </summary>
    public Action? BeforeEach { get; set; }

    /// <summary>
    /// Whether it ends as if it had finished when it's cancelled, as OllamaSharp does, rather than throwing.
    /// </summary>
    public bool EndsQuietlyWhenCancelled { get; init; }

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages,
        ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        Requests.Add(messages.ToList());
        ToolCounts.Add(options?.Tools?.Count ?? 0);

        foreach (object part in _rounds.Dequeue())
        {
            await Task.Yield();
            BeforeEach?.Invoke();

            if (EndsQuietlyWhenCancelled && cancellationToken.IsCancellationRequested)
            {
                yield break;
            }

            cancellationToken.ThrowIfCancellationRequested();

            if (part is Exception exception)
            {
                throw exception;
            }

            if (part is AIContent content)
            {
                yield return new ChatResponseUpdate(ChatRole.Assistant, [content]);
            }
            else
            {
                yield return new ChatResponseUpdate(ChatRole.Assistant, (string)part);
            }
        }
    }

    public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }
}
