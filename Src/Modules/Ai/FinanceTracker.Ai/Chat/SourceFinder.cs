using System.Text.Json;
using FinanceTracker.Ai.Contracts.Chat;
using FinanceTracker.Ai.Tools;
using Microsoft.Extensions.AI;

namespace FinanceTracker.Ai.Chat;

/// <summary>
/// Finds what an answer was worked out from in its tool calls and results, each once.
/// </summary>
internal sealed class SourceFinder
{
    /// <summary>
    /// The property of a tool's result holding its link.
    /// </summary>
    private const string LinkProperty = "link";

    private readonly Dictionary<string, string> _calls = [];
    private readonly HashSet<AiSource> _found = [];

    /// <summary>
    /// The source in <paramref name="content"/>, null when it has none, or one found already.
    /// </summary>
    /// <param name="content">The content, with the call before its result.</param>
    public AiSource? Find(AIContent content)
    {
        if (content is FunctionCallContent call)
        {
            _calls[call.CallId] = call.Name;
            return null;
        }

        if (content is not FunctionResultContent result || !_calls.TryGetValue(result.CallId, out string? tool))
        {
            return null;
        }

        if (PathIn(result.Result) is not { } path)
        {
            return null;
        }

        AiSource source = new(ToolLabel.For(tool), path);
        return _found.Add(source) ? source : null;
    }

    /// <summary>
    /// The path of the page a tool's result links to, null when it links to none. Only the path of a full address,
    /// the user is already on FinTrack.
    /// </summary>
    /// <param name="result">The result.</param>
    private static string? PathIn(object? result)
    {
        if (result is not JsonElement { ValueKind: JsonValueKind.Object } json
            || !json.TryGetProperty(LinkProperty, out JsonElement link)
            || link.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        return PageLinks.PathOf(link.GetString()!);
    }
}
