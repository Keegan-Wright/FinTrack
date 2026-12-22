using System.Globalization;
using System.Text;
using System.Text.Json;
using FinanceTracker.Ai.Contracts.Chat;

namespace FinanceTracker.Ai.Chat;

/// <summary>
/// Puts a tool's result in words, as the model was given it.
/// </summary>
internal static class SourceData
{
    /// <summary>
    /// What's left out, for the model rather than the user.
    /// </summary>
    private static readonly HashSet<string> LeftOut = ["link", "note", "id", "openLabel"];

    /// <summary>
    /// The data in a tool's result.
    /// </summary>
    /// <param name="result">The result.</param>
    public static AiSourceData From(JsonElement result)
    {
        List<AiSourceFact> facts = [];
        List<AiSourceTable> tables = [];
        Read(result, string.Empty, facts, tables);

        return new AiSourceData(facts, tables);
    }

    /// <summary>
    /// Reads an object's values and lists, and those of the objects in it.
    /// </summary>
    /// <param name="json">The object.</param>
    /// <param name="prefix">Goes before its labels, empty for none.</param>
    /// <param name="facts">Takes the values.</param>
    /// <param name="tables">Takes the lists.</param>
    private static void Read(JsonElement json, string prefix, List<AiSourceFact> facts, List<AiSourceTable> tables)
    {
        foreach (JsonProperty property in json.EnumerateObject())
        {
            if (LeftOut.Contains(property.Name))
            {
                continue;
            }

            string label = Label(prefix, property.Name);

            if (property.Value.ValueKind == JsonValueKind.Object)
            {
                Read(property.Value, label, facts, tables);
            }
            else if (IsTable(property.Value))
            {
                tables.Add(Table(label, property.Value));
            }
            else if (Value(property.Name, property.Value) is { Length: > 0 } value)
            {
                facts.Add(new AiSourceFact(label, value));
            }
        }
    }

    /// <summary>
    /// Whether a value is a list of objects.
    /// </summary>
    /// <param name="json">The value.</param>
    private static bool IsTable(JsonElement json) =>
        json.ValueKind == JsonValueKind.Array
        && json.GetArrayLength() > 0
        && json.EnumerateArray().All(static x => x.ValueKind == JsonValueKind.Object);

    /// <summary>
    /// A list of objects as a table.
    /// </summary>
    /// <param name="title">What it's of.</param>
    /// <param name="json">The list.</param>
    private static AiSourceTable Table(string title, JsonElement json)
    {
        // A value that's null is left out of its object, so no one row has every column
        List<string> names = json.EnumerateArray()
            .SelectMany(static x => x.EnumerateObject())
            .Select(static x => x.Name)
            .Distinct()
            .Where(static x => !LeftOut.Contains(x))
            .ToList();

        List<IReadOnlyList<string>> rows = [];

        foreach (JsonElement row in json.EnumerateArray())
        {
            rows.Add(names.ConvertAll(name => Cell(row, name)));
        }

        return new AiSourceTable(title, names.ConvertAll(static x => Label(string.Empty, x)), rows);
    }

    /// <summary>
    /// A row's value in a column, empty when it has none.
    /// </summary>
    /// <param name="row">The row.</param>
    /// <param name="name">The column.</param>
    private static string Cell(JsonElement row, string name)
    {
        if (row.TryGetProperty(name, out JsonElement value))
        {
            return Value(name, value);
        }

        return string.Empty;
    }

    /// <summary>
    /// A value in words, those of one that holds others one after another.
    /// </summary>
    /// <param name="name">Its name in the result.</param>
    /// <param name="json">The value.</param>
    private static string Value(string name, JsonElement json) => json.ValueKind switch
    {
        JsonValueKind.True => "Yes",
        JsonValueKind.False => "No",
        JsonValueKind.Number => Number(name, json),
        JsonValueKind.String => Text(json.GetString()!),
        JsonValueKind.Array => string.Join(", ", json.EnumerateArray()
            .Select(x => Value(name, x))
            .Where(static x => x.Length > 0)),
        JsonValueKind.Object => string.Join(" ", json.EnumerateObject()
            .Where(static x => !LeftOut.Contains(x.Name))
            .Select(static x => Value(x.Name, x.Value))
            .Where(static x => x.Length > 0)),
        _ => string.Empty
    };

    /// <summary>
    /// A number, always with pence when it's money.
    /// </summary>
    /// <param name="name">Its name in the result.</param>
    /// <param name="json">The number.</param>
    private static string Number(string name, JsonElement json)
    {
        decimal number = json.GetDecimal();

        if (ToolNumbers.IsCount(name))
        {
            return number.ToString("N0", CultureInfo.CurrentCulture);
        }

        if (ToolNumbers.IsPercent(name))
        {
            return number.ToString("0.##", CultureInfo.CurrentCulture);
        }

        return number.ToString("N2", CultureInfo.CurrentCulture);
    }

    /// <summary>
    /// Text as it is, or a date as the app shows one.
    /// </summary>
    /// <param name="text">The text.</param>
    private static string Text(string text) => SourceDetails.Day(text) ?? text;

    /// <summary>
    /// A property's name in words, e.g. <c>Money out</c> for <c>moneyOut</c>.
    /// </summary>
    /// <param name="prefix">Goes before it, empty for none.</param>
    /// <param name="name">The name.</param>
    private static string Label(string prefix, string name)
    {
        StringBuilder words = new();

        foreach (char letter in name)
        {
            if (char.IsUpper(letter) && words.Length > 0)
            {
                words.Append(' ');
            }

            words.Append(char.ToLowerInvariant(letter));
        }

        if (prefix.Length > 0)
        {
            return $"{prefix}, {words}";
        }

        words[0] = char.ToUpperInvariant(words[0]);

        return words.ToString();
    }
}
