using System.ComponentModel;
using System.Globalization;
using FinanceTracker.Contracts.Classifications;
using FinanceTracker.Contracts.Places;
using FinanceTracker.Contracts.Reports;
using FinanceTracker.Contracts.Reports.Calendar;
using FinanceTracker.Contracts.Reports.Compare;
using FinanceTracker.Contracts.Reports.Groups;
using FinanceTracker.Contracts.Reports.Inflation;
using FinanceTracker.Contracts.Reports.Trends;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Ai.Tools.Insights;

/// <summary>
/// Tools for the insights on the reports page. Trends, two months compared, needs and wants, places, inflation and
/// spending by day, worked out the same as the page.
/// </summary>
/// <param name="reportService">Works out the reports, the same as the reports page.</param>
/// <param name="filterCheck">Checks the accounts and banks asked for.</param>
/// <param name="timeProvider">The clock, whose time zone the days are in.</param>
/// <param name="pageLinks">Makes the links to the pages its results can be checked on.</param>
public sealed class InsightTools(IReportService reportService, IFilterCheck filterCheck, TimeProvider timeProvider,
    PageLinks pageLinks)
{
    /// <summary>
    /// The most days spending by day looks at in one call.
    /// </summary>
    private const int MostDays = 92;

    /// <summary>
    /// How many days spending by day looks back when no first day is given.
    /// </summary>
    private const int DefaultDays = 31;

    /// <summary>
    /// How the inflation figures are worked out, told with them so the tool's description stays short.
    /// </summary>
    private static readonly string InflationBasis =
        "This is what the user pays, not a price index. Bills compare each payment, or the average payment when it " +
        "varies with use, and only bills paid in both periods count. Places compare the average a visit, where " +
        $"there were at least {InflationWording.FewestVisits} visits in each period. Tags compare all that was " +
        "spent, so spending more often is a " +
        "rise. Never add bills, places and tags together, as the same spending can be in more than one.";

    /// <summary>
    /// Each category's latest month against its average over the months before.
    /// </summary>
    /// <param name="from">The first day.</param>
    /// <param name="to">The last day.</param>
    /// <param name="averageMonths">How many months before the latest the average is over.</param>
    /// <param name="accountIds">Only these accounts.</param>
    /// <param name="banks">Only accounts with these banks.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>The trends, or a <see cref="ToolRefusal"/> for an account or bank the user doesn't have, or an
    /// average out of range.</returns>
    [AiTool("get_trends")]
    [Description("Compares each category's spending in the latest month of a period with its average over the " +
        "months before, furthest from the average first. Use it for questions like what the user is spending more " +
        "on lately. With no last day, the latest month is the one just ended.")]
    public async Task<object> GetTrendsAsync(
        [Description("The first day, as yyyy-MM-dd. Leave out for no start.")] DateOnly? from = null,
        [Description("The last day, as yyyy-MM-dd. Leave out for the month just ended.")] DateOnly? to = null,
        [Description("How many months before the latest the average is over, 1 to 12. Leave out for 3.")]
        int averageMonths = 3,
        [Description(ToolText.AccountIds)] List<Guid>? accountIds = null,
        [Description(ToolText.Banks)] List<string>? banks = null,
        CancellationToken cancellationToken = default)
    {
        if (averageMonths is < 1 or > TrendCategories.MaxAverageMonths)
        {
            return new ToolRefusal($"The average can only be over 1 to {TrendCategories.MaxAverageMonths} months, " +
                                   "so nothing was looked up. Call again with a number in that range.");
        }

        CheckedFilters filters = await filterCheck.CheckAccountsAsync(accountIds, banks, cancellationToken);

        if (filters.Refusal is { } refusal)
        {
            return refusal;
        }

        CategoryTrendsReport trends = await reportService.GetCategoryTrendsAsync(new TrendCategories
        {
            Filters = ToolFilters.For(timeProvider, from, to, filters.AccountIds),
            AverageMonths = averageMonths
        }, cancellationToken);

        string link = pageLinks.For(ToolLinks.ReportTrends, Link(from, to, filters));
        string? month = trends.Months.Count == 0 ? null : MonthOf(trends.Months[^1]);

        List<CategoryTrend> categories = trends.Categories
            .Take(ToolText.MostRows)
            .Select(static x => new CategoryTrend(x.Category, x.Spent[^1], x.Average[^1], x.Change, x.ChangePercent))
            .ToList();

        return new TrendsSummary(month, trends.AverageMonths, categories,
            trends.Categories.Count > ToolText.MostRows, link)
        {
            Note = TrendsNote(trends),
            OnAccounts = filters.AccountNames
        };
    }

    /// <summary>
    /// Spending by category in two months side by side.
    /// </summary>
    /// <param name="month">Any day in the month looked at.</param>
    /// <param name="againstMonth">Any day in the month it's set against.</param>
    /// <param name="accountIds">Only these accounts.</param>
    /// <param name="banks">Only accounts with these banks.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>The comparison, or a <see cref="ToolRefusal"/> for an account or bank the user doesn't have, or the
    /// same month twice.</returns>
    [AiTool("compare_categories")]
    [Description("Compares spending in each category between two months, the biggest change first, with all " +
        "spending at the top. Use it for questions like why the user spent more this month than last. For totals " +
        "over any two periods use compare_periods instead.")]
    public async Task<object> CompareCategoriesAsync(
        [Description("Any day in the month to look at, as yyyy-MM-dd. Leave out for the month just ended.")]
        DateOnly? month = null,
        [Description("Any day in the month to compare it with, as yyyy-MM-dd. Leave out for the month before.")]
        DateOnly? againstMonth = null,
        [Description(ToolText.AccountIds)] List<Guid>? accountIds = null,
        [Description(ToolText.Banks)] List<string>? banks = null,
        CancellationToken cancellationToken = default)
    {
        if (month is { } first && againstMonth is { } second && first.Year == second.Year &&
            first.Month == second.Month)
        {
            return new ToolRefusal("Both days are in the same month, so nothing was looked up. Call again with " +
                                   "days in two different months.");
        }

        CheckedFilters filters = await filterCheck.CheckAccountsAsync(accountIds, banks, cancellationToken);

        if (filters.Refusal is { } refusal)
        {
            return refusal;
        }

        CategoryComparison comparison = await reportService.GetCategoryComparisonAsync(new CompareCategories
        {
            Filters = ToolFilters.For(timeProvider, null, LastDayOfLater(month, againstMonth), filters.AccountIds),
            Month = month,
            AgainstMonth = againstMonth
        }, cancellationToken);

        List<CategoryMonths> categories = comparison.Categories
            .Take(ToolText.MostRows)
            .Select(Compared)
            .ToList();

        string? against = comparison.Against is { } againstPeriod ? MonthOf(againstPeriod) : null;
        string link = pageLinks.For(ToolLinks.ReportCompare, Link(null, null, filters));

        return new CategoryComparisonSummary(MonthOf(comparison.Month), against, Compared(comparison.Total),
            categories, comparison.Categories.Count > ToolText.MostRows, link)
        {
            Note = against is null ? "There's only one month of transactions, so there's nothing to compare." : null,
            OnAccounts = filters.AccountNames
        };
    }

    /// <summary>
    /// Needs, wants and savings each month against the user's split.
    /// </summary>
    /// <param name="from">The first day.</param>
    /// <param name="to">The last day.</param>
    /// <param name="accountIds">Only these accounts.</param>
    /// <param name="banks">Only accounts with these banks.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Each month, or a <see cref="ToolRefusal"/> for an account or bank the user doesn't have.</returns>
    [AiTool("get_needs_and_wants")]
    [Description("Shows each month's money in and what went on needs, wants and savings, as amounts and shares of " +
        "money in, against the split the user aims for, e.g. 50/30/20. The groups come from the user's tags. Use " +
        "it for questions like whether the user is sticking to their budget split.")]
    public async Task<object> GetNeedsAndWantsAsync(
        [Description("The first day, as yyyy-MM-dd. Leave out for no start.")] DateOnly? from = null,
        [Description("The last day, as yyyy-MM-dd. Leave out for the month just ended.")] DateOnly? to = null,
        [Description(ToolText.AccountIds)] List<Guid>? accountIds = null,
        [Description(ToolText.Banks)] List<string>? banks = null,
        CancellationToken cancellationToken = default)
    {
        CheckedFilters filters = await filterCheck.CheckAccountsAsync(accountIds, banks, cancellationToken);

        if (filters.Refusal is { } refusal)
        {
            return refusal;
        }

        TagGroupReport groups = await reportService.GetTagGroupReportAsync(
            ToolFilters.For(timeProvider, from, to, filters.AccountIds), cancellationToken);

        List<GroupMonth> months = groups.Months
            .Reverse()
            .Take(ToolText.MostRows)
            .Select(GroupMonthOf)
            .ToList();

        string link = pageLinks.For(ToolLinks.ReportGroups, Link(from, to, filters));

        return new NeedsAndWantsSummary(groups.Split.Needs, groups.Split.Wants, groups.Split.Savings, months, link)
        {
            Note = GroupsNote(groups),
            OnAccounts = filters.AccountNames
        };
    }

    /// <summary>
    /// Where the user spent, the most first.
    /// </summary>
    /// <param name="from">The first day.</param>
    /// <param name="to">The last day.</param>
    /// <param name="name">Only places whose name has this in.</param>
    /// <param name="accountIds">Only these accounts.</param>
    /// <param name="banks">Only accounts with these banks.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>The places, or a <see cref="ToolRefusal"/> for an account or bank the user doesn't have.</returns>
    [AiTool("get_places")]
    [Description("Lists the shops and payees the user spent at, the most spent first, with how many visits, what " +
        "a visit costs on average and the last visit. Places are worked out from the bank's descriptions, and the " +
        "user can rename or merge them. Use it for questions like where the user spends most, or how often they " +
        "go somewhere.")]
    public async Task<object> GetPlacesAsync(
        [Description("The first day, as yyyy-MM-dd. Leave out for no start.")] DateOnly? from = null,
        [Description("The last day, as yyyy-MM-dd. Leave out for up to the end of the month just ended.")]
        DateOnly? to = null,
        [Description("Only places whose name, or a name the bank gives it, has this in. Leave out for all.")]
        string? name = null,
        [Description(ToolText.AccountIds)] List<Guid>? accountIds = null,
        [Description(ToolText.Banks)] List<string>? banks = null,
        CancellationToken cancellationToken = default)
    {
        CheckedFilters filters = await filterCheck.CheckAccountsAsync(accountIds, banks, cancellationToken);

        if (filters.Refusal is { } refusal)
        {
            return refusal;
        }

        PlacesReport report = await reportService.GetPlacesAsync(
            ToolFilters.For(timeProvider, from, to, filters.AccountIds), cancellationToken);

        List<PlaceSummary> matching = report.Places.Where(x => Matches(x, name)).ToList();

        List<PlaceFound> places = matching
            .Take(ToolText.MostRows)
            .Select(static x => new PlaceFound(x.Name, x.Visits, x.Spent, x.Average, x.LastVisit))
            .ToList();

        string link = pageLinks.For(ToolLinks.ReportPlaces, Link(from, to, filters));

        return new PlacesSummary(from, to, places, matching.Count > ToolText.MostRows, link)
        {
            Note = places.Count == 0 ? ToolText.NothingMatched : null,
            OnAccounts = filters.AccountNames
        };
    }

    /// <summary>
    /// What the user pays against the same dates a year earlier, from their own bills, places and tags.
    /// </summary>
    /// <param name="from">The first day.</param>
    /// <param name="to">The last day.</param>
    /// <param name="accountIds">Only these accounts.</param>
    /// <param name="banks">Only accounts with these banks.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>The comparison, or a <see cref="ToolRefusal"/> for dates the wrong way round, or an account or bank
    /// the user doesn't have.</returns>
    [AiTool("get_inflation")]
    [Description("Compares what the user pays with the same dates a year earlier, from their bills, places and " +
        "tags as three figures never to be added. Use it for questions like which bills have gone up.")]
    public async Task<object> GetInflationAsync(
        [Description("The first day, as yyyy-MM-dd. Leave out for the last full months.")] DateOnly? from = null,
        [Description("The last day, as yyyy-MM-dd. Leave out for the last full months.")] DateOnly? to = null,
        [Description(ToolText.AccountIds)] List<Guid>? accountIds = null,
        [Description(ToolText.Banks)] List<string>? banks = null,
        CancellationToken cancellationToken = default)
    {
        if (from is { } first && to is { } last && first > last)
        {
            return ToolText.DatesBackwards();
        }

        CheckedFilters filters = await filterCheck.CheckAccountsAsync(accountIds, banks, cancellationToken);

        if (filters.Refusal is { } refusal)
        {
            return refusal;
        }

        InflationReport report = await reportService.GetInflationAsync(
            ToolFilters.For(timeProvider, from, to, filters.AccountIds), cancellationToken);

        List<BillPriceFound> bills = report.BillPrices
            .Take(ToolText.MostRows)
            .Select(static x => new BillPriceFound(x.Name, x.Frequency, x.Before, x.Now, x.ChangePercent,
                x.VariesWithUse))
            .ToList();

        List<PlacePriceFound> places = report.PlacePrices
            .Take(ToolText.MostRows)
            .Select(static x => new PlacePriceFound(x.Name, x.Before, x.Now, x.ChangePercent, x.VisitsBefore,
                x.Visits))
            .ToList();

        List<TagSpendingFound> tags = report.TagSpending
            .Take(ToolText.MostRows)
            .Select(static x => new TagSpendingFound(x.Tag, x.Before, x.Now, x.ChangePercent))
            .ToList();

        bool moreThanShown = report.BillPrices.Count > ToolText.MostRows ||
                             report.PlacePrices.Count > ToolText.MostRows ||
                             report.TagSpending.Count > ToolText.MostRows;

        string link = pageLinks.For(ToolLinks.ReportInflation, Link(from, to, filters));

        return new InflationSummary(report.From, report.To, report.EarlierFrom, report.EarlierTo,
            Changed(report.Bills), Changed(report.Places), Changed(report.Tags), bills, OtherBills(report.NewBills),
            OtherBills(report.EndedBills), places, tags, moreThanShown, link)
        {
            Note = InflationNote(report),
            OnAccounts = filters.AccountNames
        };
    }

    /// <summary>
    /// What the user spent each day, with their paydays.
    /// </summary>
    /// <param name="from">The first day.</param>
    /// <param name="to">The last day.</param>
    /// <param name="accountIds">Only these accounts.</param>
    /// <param name="banks">Only accounts with these banks.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Each day's spending, or a <see cref="ToolRefusal"/> for too many days, dates the wrong way round,
    /// or an account or bank the user doesn't have.</returns>
    [AiTool("get_daily_spending")]
    [Description("Gives what the user spent each day over up to 92 days, with their paydays and the next one. Use " +
        "it for questions like which days the user spends most on, or how spending runs between paydays. For what " +
        "was bought on a day use get_days.")]
    public async Task<object> GetDailySpendingAsync(
        [Description("The first day, as yyyy-MM-dd. Leave out for 31 days before the last.")] DateOnly? from = null,
        [Description("The last day, as yyyy-MM-dd. Leave out for today.")] DateOnly? to = null,
        [Description(ToolText.AccountIds)] List<Guid>? accountIds = null,
        [Description(ToolText.Banks)] List<string>? banks = null,
        CancellationToken cancellationToken = default)
    {
        DateOnly last = to ?? DateOnly.FromDateTime(timeProvider.GetLocalNow().DateTime);
        DateOnly first = from ?? last.AddDays(1 - DefaultDays);

        if (first > last)
        {
            return ToolText.DatesBackwards();
        }

        if (last.DayNumber - first.DayNumber >= MostDays)
        {
            return new ToolRefusal($"That's more than {MostDays} days, so nothing was looked up. Call again with " +
                                   $"{MostDays} days or fewer, or use get_totals for longer periods.");
        }

        CheckedFilters filters = await filterCheck.CheckAccountsAsync(accountIds, banks, cancellationToken);

        if (filters.Refusal is { } refusal)
        {
            return refusal;
        }

        SpendingCalendar calendar = await reportService.GetSpendingCalendarAsync(
            ToolFilters.For(timeProvider, first, last, filters.AccountIds), cancellationToken);

        List<DaySpent> days = calendar.Days
            .Where(static x => x.Spent > 0)
            .OrderBy(static x => x.Date)
            .Select(static x => new DaySpent(x.Date, x.Spent, x.Payments))
            .ToList();

        List<DateOnly> paydays = calendar.Paydays.Where(x => x >= first && x <= last).Order().ToList();
        string link = pageLinks.For(ToolLinks.ReportCalendar, Link(first, last, filters));

        return new DailySpending(first, last, days.Sum(static x => x.Spent), days, paydays, calendar.NextPayday,
            link)
        {
            Note = days.Count == 0 ? "Nothing was spent on those days." : null,
            OnAccounts = filters.AccountNames
        };
    }

    /// <summary>
    /// Says when the dates cover too little for trends, or no spending matched.
    /// </summary>
    /// <param name="trends">The trends.</param>
    private static string? TrendsNote(CategoryTrendsReport trends)
    {
        if (trends.Months.Count < 2)
        {
            return "The dates cover one month or less, so there are no trends. Call again with dates over two " +
                   "months or more.";
        }

        if (trends.Categories.Count == 0)
        {
            return ToolText.NothingMatched;
        }

        return null;
    }

    /// <summary>
    /// How the figures are worked out and, when fewer months than a year are compared, why. Says so when there's not
    /// enough history to compare.
    /// </summary>
    /// <param name="report">The inflation report.</param>
    private static string InflationNote(InflationReport report)
    {
        if (!report.CanCompare)
        {
            return InflationWording.NotEnoughHistory(report) + " So there's nothing to compare yet.";
        }

        string note = InflationBasis;

        if (InflationWording.Shortened(report) is { } shortened)
        {
            note += " " + shortened;
        }

        return note;
    }

    /// <summary>
    /// A headline as the tool gives it, null for none.
    /// </summary>
    /// <param name="figure">The headline, null for none.</param>
    private static PriceChange? Changed(InflationFigure? figure)
    {
        if (figure is null)
        {
            return null;
        }

        return new PriceChange(figure.Before, figure.Now, figure.Change, figure.ChangePercent);
    }

    /// <summary>
    /// New or ended bills as the tool gives them, at most <see cref="ToolText.MostRows"/>.
    /// </summary>
    /// <param name="bills">The bills.</param>
    private static List<OtherBillFound> OtherBills(IList<InflationOtherBill> bills) =>
        bills.Take(ToolText.MostRows)
            .Select(static x => new OtherBillFound(x.Name, x.Frequency, x.Amount))
            .ToList();

    /// <summary>
    /// Says when no tags are grouped yet, or nothing matched.
    /// </summary>
    /// <param name="groups">Needs, wants and savings.</param>
    private static string? GroupsNote(TagGroupReport groups)
    {
        if (!groups.HasGroupedTags)
        {
            return "None of the user's tags are grouped as needs, wants or savings yet, so everything counts as " +
                   "other. Say they can group their tags on the Tags page.";
        }

        if (groups.Months.Count == 0)
        {
            return ToolText.NothingMatched;
        }

        return null;
    }

    /// <summary>
    /// The last day of whichever month asked for is later, so the report reaches it. Null when neither is asked for,
    /// for up to the month just ended.
    /// </summary>
    /// <param name="month">Any day in the month looked at.</param>
    /// <param name="againstMonth">Any day in the month it's set against.</param>
    private static DateOnly? LastDayOfLater(DateOnly? month, DateOnly? againstMonth)
    {
        DateOnly? later = month;

        if (againstMonth is { } against && (later is null || against > later))
        {
            later = against;
        }

        if (later is not { } day)
        {
            return null;
        }

        return new DateOnly(day.Year, day.Month, 1).AddMonths(1).AddDays(-1);
    }

    /// <summary>
    /// A category in both months, as the tool gives it.
    /// </summary>
    /// <param name="row">The category in both months.</param>
    private static CategoryMonths Compared(CategoryComparisonRow row) =>
        new(row.Category, row.Spent, row.AgainstSpent, row.Change, row.ChangePercent);

    /// <summary>
    /// A month of needs, wants and savings, as the tool gives it.
    /// </summary>
    /// <param name="month">The month.</param>
    private static GroupMonth GroupMonthOf(TagGroupReportMonth month)
    {
        decimal needs = TagGroupFigures.Amount(month, TagGroup.Need);
        decimal wants = TagGroupFigures.Amount(month, TagGroup.Want);
        decimal savings = TagGroupFigures.Amount(month, TagGroup.Savings);

        return new GroupMonth(MonthOf(month.Year, month.MonthNumber), month.MoneyIn, needs, wants, savings,
            month.Other, TagGroupFigures.ShareOfMoneyIn(month, needs), TagGroupFigures.ShareOfMoneyIn(month, wants),
            TagGroupFigures.ShareOfMoneyIn(month, savings));
    }

    /// <summary>
    /// Whether the place's name, or a name the bank gives it, has <paramref name="name"/> in, any case.
    /// </summary>
    /// <param name="place">The place.</param>
    /// <param name="name">The text, null or blank for any.</param>
    private static bool Matches(PlaceSummary place, string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return true;
        }

        string trimmed = name.Trim();

        return place.Name.Contains(trimmed, StringComparison.OrdinalIgnoreCase) ||
               place.BankNames.Any(x => x.Contains(trimmed, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// e.g. <c>2026-11</c>.
    /// </summary>
    /// <param name="period">The month.</param>
    private static string MonthOf(ReportPeriod period) => MonthOf(period.Year, period.MonthNumber);

    /// <summary>
    /// e.g. <c>2026-11</c>.
    /// </summary>
    /// <param name="year">The year.</param>
    /// <param name="month">The month, 1 to 12.</param>
    private static string MonthOf(int year, int month) =>
        new DateOnly(year, month, 1).ToString("yyyy-MM", CultureInfo.InvariantCulture);

    /// <summary>
    /// The filters a link opens the report with.
    /// </summary>
    /// <param name="from">The first day, null for no start.</param>
    /// <param name="to">The last day, null for no end.</param>
    /// <param name="filters">The accounts it's narrowed to.</param>
    private static TransactionFilterLink Link(DateOnly? from, DateOnly? to, CheckedFilters filters) =>
        new() { From = from, To = to, AccountIds = filters.AccountIds ?? [] };
}
