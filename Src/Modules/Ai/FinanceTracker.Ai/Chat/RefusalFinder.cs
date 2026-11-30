using System.Text.Json;
using Microsoft.Extensions.AI;

namespace FinanceTracker.Ai.Chat;

/// <summary>
/// Finds the lookups a tool refused in an answer's tool calls and results, each once, and puts them in words from the
/// call itself. See <see cref="FinanceTracker.Ai.Tools.ToolRefusal"/>.
/// </summary>
internal sealed class RefusalFinder
{
    /// <summary>
    /// The property only a refusal has.
    /// </summary>
    private const string ProblemProperty = "problem";

    /// <summary>
    /// The tags asked for in a call, and the user's own in a refusal.
    /// </summary>
    private const string TagsProperty = "tags";

    /// <summary>
    /// What the tool was given that it doesn't take.
    /// </summary>
    private const string UnknownArgumentsProperty = "unknownArguments";

    private readonly Dictionary<string, FunctionCallContent> _calls = [];
    private readonly HashSet<string> _found = [];

    /// <summary>
    /// What was refused in <paramref name="content"/>, e.g. <c>Looked for Eating Out, there's no such tag</c>, null
    /// when nothing was, or it's been found already.
    /// </summary>
    /// <param name="content">The content, with the call before its result.</param>
    public string? Find(AIContent content)
    {
        if (content is FunctionCallContent made)
        {
            _calls[made.CallId] = made;
            return null;
        }

        if (content is not FunctionResultContent { Result: JsonElement { ValueKind: JsonValueKind.Object } json } result
            || !json.TryGetProperty(ProblemProperty, out _)
            || !_calls.TryGetValue(result.CallId, out FunctionCallContent? call))
        {
            return null;
        }

        string refusal = Describe(call, json);
        return _found.Add(refusal) ? refusal : null;
    }

    /// <summary>
    /// What was refused in words.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="refusal">The refusal.</param>
    private static string Describe(FunctionCallContent call, JsonElement refusal)
    {
        if (refusal.TryGetProperty(UnknownArgumentsProperty, out JsonElement arguments)
            && arguments.ValueKind == JsonValueKind.Array)
        {
            return $"{ToolLabel.For(call.Name)} can't be looked up by {string.Join(" or ", Texts(arguments))}";
        }

        if (!refusal.TryGetProperty(TagsProperty, out JsonElement own))
        {
            return "Looked for an account that isn't there";
        }

        HashSet<string> known = Texts(own).ToHashSet(StringComparer.OrdinalIgnoreCase);
        List<string> unknown = [];
        if (call.Arguments?.TryGetValue(TagsProperty, out object? asked) == true)
        {
            JsonElement tags = JsonSerializer.SerializeToElement(asked, AIJsonUtilities.DefaultOptions);
            unknown = Texts(tags).Where(x => !known.Contains(x)).ToList();
        }

        return unknown.Count switch
        {
            0 => "Looked for a tag that isn't there",
            1 => $"Looked for {unknown[0]}, there's no such tag",
            _ => $"Looked for {string.Join(" and ", unknown)}, there are no such tags"
        };
    }

    /// <summary>
    /// The texts in a list, none when it isn't one.
    /// </summary>
    /// <param name="json">The list.</param>
    private static List<string> Texts(JsonElement json)
    {
        if (json.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return json.EnumerateArray().Select(static x => x.ToString().Trim()).ToList();
    }
}
