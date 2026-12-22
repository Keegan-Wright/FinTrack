using System.Text.Json;
using Microsoft.Extensions.AI;

namespace FinanceTracker.Ai.Chat;

/// <summary>
/// Messages as they're saved, the same whichever provider they came from, so any can carry a conversation on.
/// </summary>
internal static class MessageJson
{
    /// <summary>
    /// A message as JSON. Only what was said, the tools called and their results.
    /// </summary>
    /// <param name="message">The message.</param>
    public static string Write(ChatMessage message)
    {
        List<AIContent> contents = [];

        foreach (AIContent content in message.Contents)
        {
            if (Plain(content) is { } plain)
            {
                contents.Add(plain);
            }
        }

        return JsonSerializer.Serialize(new ChatMessage(message.Role, contents), AIJsonUtilities.DefaultOptions);
    }

    /// <summary>
    /// A message from its JSON.
    /// </summary>
    /// <param name="json">The JSON.</param>
    public static ChatMessage Read(string json) =>
        JsonSerializer.Deserialize<ChatMessage>(json, AIJsonUtilities.DefaultOptions)!;

    /// <summary>
    /// A content with only what's kept of it, null for one that isn't kept.
    /// </summary>
    /// <param name="content">The content.</param>
    private static AIContent? Plain(AIContent content)
    {
        // Reasoning before text, in case it's ever a kind of text
        if (content is TextReasoningContent)
        {
            return null;
        }

        if (content is TextContent text)
        {
            return new TextContent(text.Text);
        }

        if (content is FunctionCallContent call)
        {
            return new FunctionCallContent(call.CallId, call.Name, call.Arguments)
            {
                // Says it's been called, so it isn't again when it's sent back
                InformationalOnly = call.InformationalOnly
            };
        }

        if (content is FunctionResultContent result)
        {
            return new FunctionResultContent(result.CallId, result.Result);
        }

        return null;
    }
}
