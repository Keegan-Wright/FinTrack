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

    /// <summary>
    /// The property of a tool's result saying what a button opening its link says, see
    /// <see cref="AiSource.OpenLabel"/>.
    /// </summary>
    private const string OpenLabelProperty = "openLabel";

    /// <summary>
    /// The properties holding what was found, or how many transactions there were.
    /// </summary>
    private static readonly HashSet<string> FoundProperties =
    [
        "transactions", "groups", "payments", "debts", "goals", "accounts", "banks", "balances", "items", "events",
        "incomes", "rules", "bills", "suggestions"
    ];

    private readonly Dictionary<string, FunctionCallContent> _calls = [];
    private readonly HashSet<(string Name, string Path, string? Details)> _found = [];

    /// <summary>
    /// The source in <paramref name="content"/>, null when it has none, or one found already.
    /// </summary>
    /// <param name="content">The content, with the call before its result.</param>
    public AiSource? Find(AIContent content)
    {
        if (content is FunctionCallContent made)
        {
            _calls[made.CallId] = made;

            return null;
        }

        if (content is not FunctionResultContent { Result: JsonElement { ValueKind: JsonValueKind.Object } json } result

            || !_calls.TryGetValue(result.CallId, out FunctionCallContent? call)
            || PathIn(json) is not { } path)
        {
            return null;
        }

        string name = ToolLabel.For(call.Name);
        string? details = SourceDetails.For(call);

        if (!_found.Add((name, path, details)))
        {
            return null;
        }

        return new AiSource(name, path, details, SourceData.From(json), FoundNothing(json), OpenLabelIn(json));
    }

    /// <summary>
    /// What a button opening a result's link says, null when it has none.
    /// </summary>
    /// <param name="json">The result.</param>
    private static string? OpenLabelIn(JsonElement json)
    {
        if (json.TryGetProperty(OpenLabelProperty, out JsonElement label) && label.ValueKind == JsonValueKind.String)
        {
            return label.GetString();
        }

        return null;
    }

    /// <summary>
    /// Whether a tool found nothing, every count and list of what it found being empty.
    /// </summary>
    /// <param name="json">The result.</param>
    private static bool FoundNothing(JsonElement json)
    {
        List<bool> empty = EmptyIn(json).ToList();

        return empty.Count > 0 && empty.TrueForAll(static x => x);
    }

    /// <summary>
    /// Whether each count and list of what was found in a result is empty.
    /// </summary>
    /// <param name="json">The result.</param>
    private static IEnumerable<bool> EmptyIn(JsonElement json)
    {
        foreach (JsonProperty property in json.EnumerateObject())
        {
            if (property.Value.ValueKind == JsonValueKind.Object)
            {
                foreach (bool empty in EmptyIn(property.Value))
                {
                    yield return empty;
                }
            }
            else if (FoundProperties.Contains(property.Name))
            {
                yield return IsEmpty(property.Value);
            }
        }
    }

    /// <summary>
    /// Whether a count or list is empty.
    /// </summary>
    /// <param name="json">The count or list.</param>
    private static bool IsEmpty(JsonElement json)
    {
        if (json.ValueKind == JsonValueKind.Number)
        {
            return json.GetDecimal() == 0;
        }

        return json.ValueKind == JsonValueKind.Array && json.GetArrayLength() == 0;
    }

    /// <summary>
    /// The path of the page a tool's result links to, its own or one of its parts', null when it links to none. Only
    /// the path of a full address, the user is already on FinTrack.
    /// </summary>
    /// <param name="json">The result.</param>
    private static string? PathIn(JsonElement json)
    {
        if (json.TryGetProperty(LinkProperty, out JsonElement link) && link.ValueKind == JsonValueKind.String)
        {
            return PageLinks.PathOf(link.GetString()!);
        }

        foreach (JsonProperty property in json.EnumerateObject())
        {
            if (property.Value.ValueKind == JsonValueKind.Object && PathIn(property.Value) is { } path)
            {
                return path;
            }
        }

        return null;
    }
}
