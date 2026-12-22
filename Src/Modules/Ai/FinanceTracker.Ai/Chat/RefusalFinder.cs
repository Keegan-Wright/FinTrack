using System.Text.Json;
using FinanceTracker.Ai.Tools;
using Microsoft.Extensions.AI;

namespace FinanceTracker.Ai.Chat;

/// <summary>
/// Finds the lookups a tool refused in an answer's tool calls and results, each once, and puts them in words from the
/// call itself. See <see cref="ToolRefusal"/>.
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
    /// The banks asked for in a call, and the user's own in a refusal.
    /// </summary>
    private const string BanksProperty = "banks";

    /// <summary>
    /// The user's accounts in a refusal.
    /// </summary>
    private const string AccountsProperty = "accounts";

    /// <summary>
    /// The names there were to choose from in a refusal.
    /// </summary>
    private const string NamesProperty = "names";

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

        if (refusal.TryGetProperty(TagsProperty, out JsonElement tags))
        {
            return Missing(Unknown(call, TagsProperty, Texts(tags)), "tag");
        }

        if (refusal.TryGetProperty(BanksProperty, out JsonElement banks))
        {
            List<string> own = Texts(banks);

            return Missing(Asked(call, BanksProperty).FindAll(x => !own.Exists(bank => NameMatch.IsBank(bank, x))),
                "bank");
        }

        if (refusal.TryGetProperty(AccountsProperty, out _))
        {
            return "Looked for an account that isn't there";
        }

        string label = ToolLabel.For(call.Name);
        object? name = null;
        call.Arguments?.TryGetValue("name", out name);

        if (refusal.TryGetProperty(NamesProperty, out _) && name is not null)
        {
            return $"Looked for {name} in {label.ToLowerInvariant()}, it isn't clear which";
        }

        return $"{label} couldn't be looked up that way";
    }

    /// <summary>
    /// What wasn't there in words.
    /// </summary>
    /// <param name="unknown">What was asked for that isn't there.</param>
    /// <param name="kind">What they are.</param>
    private static string Missing(List<string> unknown, string kind) => unknown.Count switch
    {
        0 => $"Looked for a {kind} that isn't there",
        1 => $"Looked for {unknown[0]}, there's no such {kind}",
        _ => $"Looked for {string.Join(" and ", unknown)}, there are no such {kind}s"
    };

    /// <summary>
    /// What a call asked for that the user doesn't have.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="argument">The argument that asked.</param>
    /// <param name="own">What the user has.</param>
    private static List<string> Unknown(FunctionCallContent call, string argument, List<string> own)
    {
        HashSet<string> known = own.ToHashSet(StringComparer.OrdinalIgnoreCase);

        return Asked(call, argument).FindAll(x => !known.Contains(x));
    }

    /// <summary>
    /// What a call asked for in a list, none when it didn't.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="argument">The argument that asked.</param>
    private static List<string> Asked(FunctionCallContent call, string argument)
    {
        if (call.Arguments?.TryGetValue(argument, out object? asked) != true)
        {
            return [];
        }

        return Texts(JsonSerializer.SerializeToElement(asked, AIJsonUtilities.DefaultOptions));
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
