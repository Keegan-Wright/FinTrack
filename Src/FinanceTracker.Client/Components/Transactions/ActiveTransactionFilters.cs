using FinanceTracker.Contracts.Transactions;
using MudBlazor;

namespace FinanceTracker.Client.Components.Transactions;

/// <summary>
/// The filters chosen in <see cref="TransactionFilters"/>.
/// </summary>
/// <param name="ProviderIds">The banks chosen.</param>
/// <param name="AccountIds">The accounts chosen.</param>
/// <param name="Categories">The bank's categories chosen.</param>
/// <param name="TransactionTypes">Money in, money out or both.</param>
/// <param name="TransactionTags">The tags chosen.</param>
/// <param name="DateRange">The dates chosen, null for any.</param>
/// <param name="SearchTerm">The text searched for, empty for none.</param>
/// <param name="BillIds">The bills chosen.</param>
/// <param name="DebtIds">The debts chosen.</param>
/// <param name="SavingsGoalIds">The savings goals chosen.</param>
/// <param name="Currencies">The currencies chosen, by ISO code.</param>
public sealed record ActiveTransactionFilters(
    IEnumerable<Guid> ProviderIds,
    IEnumerable<Guid> AccountIds,
    IEnumerable<string> Categories,
    IEnumerable<string> TransactionTypes,
    IEnumerable<string> TransactionTags,
    DateRange? DateRange,
    string SearchTerm,
    IEnumerable<Guid> BillIds,
    IEnumerable<Guid> DebtIds,
    IEnumerable<Guid> SavingsGoalIds,
    IEnumerable<string> Currencies)
{
    /// <summary>
    /// Nothing filtered, every transaction.
    /// </summary>
    public static ActiveTransactionFilters None { get; } = new([], [], [], [], [], null, string.Empty, [], [], [], []);

    /// <summary>
    /// How many days back the transactions page starts, rather than loading years of history every visit.
    /// </summary>
    public const int RecentDays = 30;

    /// <summary>
    /// The last <see cref="RecentDays"/> days up to <paramref name="today"/>, what the transactions page starts with.
    /// </summary>
    /// <param name="today">Today, where the user is.</param>
    public static ActiveTransactionFilters Recent(DateTime today) =>
        None with { DateRange = DateRangePresets.Find(RecentPeriod, today) };

    /// <summary>
    /// <see cref="Recent"/>'s quick pick, so a view saved without other dates keeps to the last 30 days.
    /// </summary>
    public const string RecentPeriod = TransactionFilterPeriods.Last30Days;

    /// <summary>
    /// The filters a link opens the page with, a quick pick's dates from <paramref name="today"/>.
    /// </summary>
    /// <param name="link">The link's filters.</param>
    /// <param name="today">Today where the user is.</param>
    public static ActiveTransactionFilters From(TransactionFilterLink link, DateTime today)
    {
        ArgumentNullException.ThrowIfNull(link);

        return None with
        {
            ProviderIds = link.ProviderIds,
            AccountIds = link.AccountIds,
            Categories = link.Categories,
            TransactionTypes = link.Types,
            TransactionTags = link.Tags,
            DateRange = DatesOf(link, today),
            SearchTerm = link.Text ?? string.Empty,
            BillIds = link.BillIds,
            DebtIds = link.DebtIds,
            SavingsGoalIds = link.SavingsGoalIds,
            Currencies = link.Currencies
        };
    }

    /// <summary>
    /// The filters as a link to the page, a quick pick kept as its name so it moves with the days.
    /// </summary>
    public TransactionFilterLink ToLink()
    {
        string? period = null;
        DateOnly? from = null;
        DateOnly? to = null;

        if (DateRange is PresetDateRange preset)
        {
            period = preset.Period;
        }
        else
        {
            from = DayOf(DateRange?.Start);
            to = DayOf(DateRange?.End);
        }

        string? text = null;

        if (!string.IsNullOrWhiteSpace(SearchTerm))
        {
            text = SearchTerm.Trim();
        }

        return new TransactionFilterLink
        {
            Period = period,
            From = from,
            To = to,
            ProviderIds = ProviderIds.ToList(),
            AccountIds = AccountIds.ToList(),
            Categories = Categories.ToList(),
            Types = TransactionTypes.ToList(),
            Tags = TransactionTags.ToList(),
            Text = text,
            BillIds = BillIds.ToList(),
            DebtIds = DebtIds.ToList(),
            SavingsGoalIds = SavingsGoalIds.ToList(),
            Currencies = Currencies.ToList()
        };
    }

    /// <summary>
    /// The filters as the request the transaction and report services take, the dates as whole days where the user
    /// is (<paramref name="timeZone"/>).
    /// </summary>
    /// <param name="timeZone">Where the user is, for the date range's days.</param>
    public FilterTransactions ToRequest(TimeZoneInfo timeZone) => new()
    {
        AccountIds = AccountIds.ToList(),
        ProviderIds = ProviderIds.ToList(),
        Categories = Categories.ToList(),
        Types = TransactionTypes.ToList(),
        Tags = TransactionTags.ToList(),
        BillIds = BillIds.ToList(),
        DebtIds = DebtIds.ToList(),
        SavingsGoalIds = SavingsGoalIds.ToList(),
        Currencies = Currencies.ToList(),
        SearchTerm = SearchTerm,
        FromDate = StartOf(DateRange?.Start, timeZone),
        // The end date is a whole day, through to its last tick.
        ToDate = EndOf(DateRange?.End, timeZone)
    };

    /// <summary>
    /// When <paramref name="day"/> starts where the user is, in UTC. Null for none.
    /// </summary>
    /// <param name="day">The day.</param>
    /// <param name="timeZone">Where the user is.</param>
    private static DateTime? StartOf(DateTime? day, TimeZoneInfo timeZone)
    {
        if (day is not { } date)
        {
            return null;
        }

        return LocalDays.StartUtc(date, timeZone);
    }

    /// <summary>
    /// When <paramref name="day"/> ends where the user is, in UTC. Null for none.
    /// </summary>
    /// <param name="day">The day.</param>
    /// <param name="timeZone">Where the user is.</param>
    private static DateTime? EndOf(DateTime? day, TimeZoneInfo timeZone)
    {
        if (day is not { } date)
        {
            return null;
        }

        return LocalDays.EndUtc(date, timeZone);
    }

    /// <summary>
    /// The dates a link names, a quick pick's from <paramref name="today"/>. Null for any time.
    /// </summary>
    /// <param name="link">The link's filters.</param>
    /// <param name="today">Today where the user is.</param>
    private static DateRange? DatesOf(TransactionFilterLink link, DateTime today)
    {
        PresetDateRange? preset = DateRangePresets.Find(link.Period, today);

        if (preset is not null)
        {
            return preset;
        }

        if (link.From is null && link.To is null)
        {
            return null;
        }

        return new DateRange(link.From?.ToDateTime(TimeOnly.MinValue), link.To?.ToDateTime(TimeOnly.MinValue));
    }

    /// <summary>
    /// A date's day, null for none.
    /// </summary>
    /// <param name="date">The date.</param>
    private static DateOnly? DayOf(DateTime? date)
    {
        if (date is not { } day)
        {
            return null;
        }

        return DateOnly.FromDateTime(day);
    }
}
