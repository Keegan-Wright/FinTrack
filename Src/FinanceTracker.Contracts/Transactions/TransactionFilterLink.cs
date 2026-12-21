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
    private const string PeriodName = "period";
    private const string BankName = "bank";
    private const string CategoryName = "category";
    private const string TypeName = "type";
    private const string BillName = "bill";
    private const string DebtName = "debt";
    private const string GoalName = "goal";
    private const string CurrencyName = "currency";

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
    /// Dates relative to today, e.g. <c>last-3-months</c>, in place of <see cref="From"/> and <see cref="To"/>, so a
    /// saved view keeps moving with the days. Null for fixed dates or none.
    /// </summary>
    public string? Period { get; init; }

    /// <summary>
    /// Only accounts with these banks, empty for all.
    /// </summary>
    public IReadOnlyList<Guid> ProviderIds { get; init; } = [];

    /// <summary>
    /// Only these bank categories, empty for all.
    /// </summary>
    public IReadOnlyList<string> Categories { get; init; } = [];

    /// <summary>
    /// Only these transaction types, empty for all.
    /// </summary>
    public IReadOnlyList<string> Types { get; init; } = [];

    /// <summary>
    /// Only payments of these bills, empty for all.
    /// </summary>
    public IReadOnlyList<Guid> BillIds { get; init; } = [];

    /// <summary>
    /// Only payments off these debts, empty for all.
    /// </summary>
    public IReadOnlyList<Guid> DebtIds { get; init; } = [];

    /// <summary>
    /// Only what counts towards these savings goals, empty for all.
    /// </summary>
    public IReadOnlyList<Guid> SavingsGoalIds { get; init; } = [];

    /// <summary>
    /// Only those in these currencies, empty for all.
    /// </summary>
    public IReadOnlyList<string> Currencies { get; init; } = [];

    /// <summary>
    /// Whether the link filters by nothing, as when the page is opened from the menu.
    /// </summary>
    public bool IsEmpty =>
        From is null && To is null && Period is null && AccountIds.Count == 0 && Tags.Count == 0 &&
        string.IsNullOrWhiteSpace(Text) && ProviderIds.Count == 0 && Categories.Count == 0 && Types.Count == 0 &&
        BillIds.Count == 0 && DebtIds.Count == 0 && SavingsGoalIds.Count == 0 && Currencies.Count == 0;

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
            AccountIds = Ids(values[AccountName]),
            Tags = values[TagName].ToList(),
            Text = values[TextName].FirstOrDefault(),
            Period = values[PeriodName].FirstOrDefault(),
            ProviderIds = Ids(values[BankName]),
            Categories = values[CategoryName].ToList(),
            Types = values[TypeName].ToList(),
            BillIds = Ids(values[BillName]),
            DebtIds = Ids(values[DebtName]),
            SavingsGoalIds = Ids(values[GoalName]),
            Currencies = values[CurrencyName].ToList()
        };
    }

    /// <summary>
    /// What goes on the end of a page's address, empty without any filters.
    /// </summary>
    public string Write()
    {
        List<string> parts = [];

        if (!string.IsNullOrWhiteSpace(Period))
        {
            parts.Add($"{PeriodName}={Uri.EscapeDataString(Period)}");
        }
        else
        {
            AddDay(parts, FromName, From);
            AddDay(parts, ToName, To);
        }

        AddAll(parts, BankName, ProviderIds.Select(static x => x.ToString()));
        AddAll(parts, AccountName, AccountIds.Select(static x => x.ToString()));
        AddAll(parts, CategoryName, Categories);
        AddAll(parts, TypeName, Types);
        AddAll(parts, TagName, Tags);
        AddAll(parts, BillName, BillIds.Select(static x => x.ToString()));
        AddAll(parts, DebtName, DebtIds.Select(static x => x.ToString()));
        AddAll(parts, GoalName, SavingsGoalIds.Select(static x => x.ToString()));
        AddAll(parts, CurrencyName, Currencies);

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
    /// Adds each of <paramref name="values"/> under <paramref name="name"/>.
    /// </summary>
    /// <param name="parts">Takes the parts.</param>
    /// <param name="name">Their name.</param>
    /// <param name="values">The values.</param>
    private static void AddAll(List<string> parts, string name, IEnumerable<string> values) =>
        parts.AddRange(values.Select(x => $"{name}={Uri.EscapeDataString(x)}"));

    /// <summary>
    /// The values that are ids, the rest left out.
    /// </summary>
    /// <param name="values">The values.</param>
    private static List<Guid> Ids(IEnumerable<string> values)
    {
        List<Guid> ids = [];

        foreach (string value in values)
        {
            if (Guid.TryParse(value, out Guid id))
            {
                ids.Add(id);
            }
        }

        return ids;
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
