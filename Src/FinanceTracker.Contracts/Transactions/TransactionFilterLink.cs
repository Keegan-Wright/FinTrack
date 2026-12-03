using System.Globalization;

namespace FinanceTracker.Contracts.Transactions;

/// <summary>
/// The filters a link to the transactions page or a report opens it with. They go after the address's #, which
/// browsers never send, so what's filtered doesn't reach a server's logs.
/// </summary>
public sealed record TransactionFilterLink
{
    private const string DayFormat = "yyyy-MM-dd";
    private const string FromName = "from";
    private const string ToName = "to";
    private const string AccountName = "account";
    private const string TagName = "tag";
    private const string TextName = "text";

    /// <summary>
    /// The first day, null for no start.
    /// </summary>
    public DateOnly? From { get; init; }

    /// <summary>
    /// The last day, null for no end.
    /// </summary>
    public DateOnly? To { get; init; }

    /// <summary>
    /// Only these accounts, empty for all.
    /// </summary>
    public IReadOnlyList<Guid> AccountIds { get; init; } = [];

    /// <summary>
    /// Only transactions with one of these tags, empty for all.
    /// </summary>
    public IReadOnlyList<string> Tags { get; init; } = [];

    /// <summary>
    /// Only transactions whose description contains this, null for all.
    /// </summary>
    public string? Text { get; init; }

    /// <summary>
    /// Whether the link filters by nothing, as when the page is opened from the menu.
    /// </summary>
    public bool IsEmpty =>
        From is null && To is null && AccountIds.Count == 0 && Tags.Count == 0 && string.IsNullOrWhiteSpace(Text);

    /// <summary>
    /// The filters in an address, none when it has none. Anything that can't be read is left out.
    /// </summary>
    /// <param name="address">The address.</param>
    public static TransactionFilterLink Read(string address)
    {
        int start = address.IndexOf('#', StringComparison.Ordinal);
        if (start < 0)
        {
            return new TransactionFilterLink();
        }

        ILookup<string, string> values = address[(start + 1)..]
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(static x => x.Split('=', 2))
            .Where(static x => x.Length == 2)
            .ToLookup(static x => x[0], static x => Uri.UnescapeDataString(x[1]));
        return new TransactionFilterLink
        {
            From = Day(values[FromName]),
            To = Day(values[ToName]),
            AccountIds = values[AccountName]
                .Select(static x => Guid.TryParse(x, out Guid id) ? id : (Guid?)null)
                .OfType<Guid>()
                .ToList(),
            Tags = values[TagName].ToList(),
            Text = values[TextName].FirstOrDefault()
        };
    }

    /// <summary>
    /// What goes on the end of a page's address, empty without any filters.
    /// </summary>
    public string Write()
    {
        List<string> parts = [];
        AddDay(parts, FromName, From);
        AddDay(parts, ToName, To);
        parts.AddRange(AccountIds.Select(static x => $"{AccountName}={x}"));
        parts.AddRange(Tags.Select(static x => $"{TagName}={Uri.EscapeDataString(x)}"));
        if (!string.IsNullOrWhiteSpace(Text))
        {
            parts.Add($"{TextName}={Uri.EscapeDataString(Text)}");
        }

        if (parts.Count == 0)
        {
            return string.Empty;
        }

        return $"#{string.Join('&', parts)}";
    }

    /// <summary>
    /// Adds a day, when there is one.
    /// </summary>
    /// <param name="parts">Takes the parts.</param>
    /// <param name="name">Its name.</param>
    /// <param name="day">The day.</param>
    private static void AddDay(List<string> parts, string name, DateOnly? day)
    {
        if (day is { } date)
        {
            parts.Add($"{name}={date.ToString(DayFormat, CultureInfo.InvariantCulture)}");
        }
    }

    /// <summary>
    /// The first value as a day, null when there's none or it isn't one.
    /// </summary>
    /// <param name="values">The values.</param>
    private static DateOnly? Day(IEnumerable<string> values)
    {
        if (DateOnly.TryParseExact(values.FirstOrDefault(), DayFormat, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out DateOnly day))
        {
            return day;
        }

        return null;
    }
}
