using System.ComponentModel;
using FinanceTracker.Contracts.Reports.Account;
using FinanceTracker.Contracts.Reports.Category;
using FinanceTracker.Contracts.Reports.SpentInTimePeriod;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Infrastructure.Common.Accounts;

namespace FinanceTracker.Ai.Tools.Spending;

/// <summary>
/// Tools for how much the user spent and received.
/// </summary>
/// <param name="reportService">Works out the totals, the same as the reports pages.</param>
/// <param name="accountReader">Reads the accounts.</param>
/// <param name="filterCheck">Checks the tags, accounts and banks asked for.</param>
/// <param name="timeProvider">The clock, whose time zone the days are in.</param>
/// <param name="pageLinks">Makes the links to the pages its results can be checked on.</param>
public sealed class SpendingTools(IReportService reportService, IAccountReader accountReader,
    IFilterCheck filterCheck, TimeProvider timeProvider, PageLinks pageLinks)
{
    /// <summary>
    /// Money in and out over a period.
    /// </summary>
    /// <param name="from">The first day.</param>
    /// <param name="to">The last day.</param>
    /// <param name="accountIds">Only these accounts.</param>
    /// <param name="banks">Only accounts with these banks.</param>
    /// <param name="tags">Only these tags.</param>
    /// <param name="text">Only transactions with this text.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>The totals, or a <see cref="ToolRefusal"/> for a tag, account or bank the user doesn't
    /// have.</returns>
    [AiTool("get_totals")]
    [Description("Totals the money in and out over a period, and how many transactions, optionally for some banks, " +
        "accounts, tags or a shop's name only. Use it for how much, or whether, the user spent somewhere. Given " +
        "several tags it counts a transaction with any of them once. Transfers between the user's own accounts " +
        "aren't counted.")]
    public async Task<object> GetTotalsAsync(
        [Description("The first day, as yyyy-MM-dd. Leave out for no start.")] DateOnly? from = null,
        [Description("The last day, as yyyy-MM-dd. Leave out for up to today.")] DateOnly? to = null,
        [Description(ToolText.AccountIds)] List<Guid>? accountIds = null,
        [Description(ToolText.Banks)] List<string>? banks = null,
        [Description("Only transactions with one of these tags, from list_tags. Leave out for all.")]
        List<string>? tags = null,
        [Description(ToolText.Text)] string? text = null,
        CancellationToken cancellationToken = default)
    {
        CheckedFilters filters =
            await filterCheck.CheckAsync(new AskedFilters(tags, accountIds, banks), cancellationToken);

        if (filters.Refusal is { } refusal)
        {
            return refusal;
        }

        PeriodTotals totals = await TotalsAsync(from, to, filters, text, cancellationToken);
        List<string> tagsNamed = await filterCheck.TagsNamedAsync(text, cancellationToken);

        if (tagsNamed.Count == 0)
        {
            return totals;
        }

        if (totals.Transactions == 0)
        {
            return ToolText.TagAsText(tagsNamed);
        }

        return totals with { Note = ToolText.AlsoATag(tagsNamed) };
    }

    /// <summary>
    /// Money in and out over a period for each tag or account.
    /// </summary>
    /// <param name="by">What it's for each of.</param>
    /// <param name="from">The first day.</param>
    /// <param name="to">The last day.</param>
    /// <param name="accountIds">Only these accounts.</param>
    /// <param name="banks">Only accounts with these banks.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>The breakdown, or a <see cref="ToolRefusal"/> for an account or bank the user doesn't have.</returns>
    [AiTool("get_spending_breakdown")]
    [Description("Gives a period's money in and out for each tag or account, biggest spending first. Use it for " +
        "questions like what the user spends most on. A transaction counts under every tag it has, so never add " +
        "tags up. For several tags together use get_totals with all of them, which counts each transaction once.")]
    public async Task<object> GetSpendingBreakdownAsync(
        [Description("Tag or Account.")] SpendingGrouping by,
        [Description("The first day, as yyyy-MM-dd. Leave out for no start.")] DateOnly? from = null,
        [Description("The last day, as yyyy-MM-dd. Leave out for up to today.")] DateOnly? to = null,
        [Description(ToolText.AccountIds)] List<Guid>? accountIds = null,
        [Description(ToolText.Banks)] List<string>? banks = null,
        CancellationToken cancellationToken = default)
    {
        CheckedFilters filters = await filterCheck.CheckAccountsAsync(accountIds, banks, cancellationToken);

        if (filters.Refusal is { } refusal)
        {
            return refusal;
        }

        FilterTransactions filter = ToolFilters.For(timeProvider, from, to, filters.AccountIds);
        TransactionFilterLink narrowed = Filters(from, to, filters, null);
        List<SpendingGroup> groups = [];
        string link;

        if (by == SpendingGrouping.Tag)
        {
            link = pageLinks.For(ToolLinks.ReportByTag, narrowed);

            await foreach (SpentInCategoryReport report in reportService
                .GetCategoryBreakdownReportAsync(filter, cancellationToken))
            {
                groups.Add(new SpendingGroup(report.Category, report.TotalIn, -report.TotalOut,
                    report.TotalTransactions));
            }
        }
        else
        {
            link = pageLinks.For(ToolLinks.ReportByAccount, narrowed);

            Dictionary<Guid, string> names = (await accountReader.GetAccountsAsync(cancellationToken))
                .ToDictionary(static x => x.Id, AccountLabel.For);

            await foreach (SpentInAccountReport report in reportService
                .GetAccountBreakdownReportAsync(filter, cancellationToken))
            {
                groups.Add(new SpendingGroup(names.GetValueOrDefault(report.AccountId, report.AccountName),
                    report.TotalIn, -report.TotalOut, report.TotalTransactions));
            }
        }

        List<SpendingGroup> biggestFirst = groups
            .OrderByDescending(static x => x.MoneyOut)
            .Take(ToolText.MostRows)
            .ToList();

        return new SpendingBreakdown(from, to, by, biggestFirst, groups.Count > ToolText.MostRows, link)
        {
            Note = NoteFor(by, groups),
            OnAccounts = filters.AccountNames
        };
    }

    /// <summary>
    /// Two periods' money in and out side by side.
    /// </summary>
    /// <param name="firstFrom">The first period's first day.</param>
    /// <param name="firstTo">The first period's last day.</param>
    /// <param name="secondFrom">The second period's first day.</param>
    /// <param name="secondTo">The second period's last day.</param>
    /// <param name="accountIds">Only these accounts.</param>
    /// <param name="banks">Only accounts with these banks.</param>
    /// <param name="tags">Only these tags.</param>
    /// <param name="text">Only transactions with this text.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>The comparison, or a <see cref="ToolRefusal"/> for a tag, account or bank the user doesn't
    /// have.</returns>
    [AiTool("compare_periods")]
    [Description("Compares money in and out between two periods, optionally for some banks, accounts, tags or a " +
        "shop's name only. Use it for questions like this year against last year.")]
    public async Task<object> ComparePeriodsAsync(
        [Description("The first period's first day, as yyyy-MM-dd.")] DateOnly firstFrom,
        [Description("The first period's last day, as yyyy-MM-dd.")] DateOnly firstTo,
        [Description("The second period's first day, as yyyy-MM-dd.")] DateOnly secondFrom,
        [Description("The second period's last day, as yyyy-MM-dd.")] DateOnly secondTo,
        [Description(ToolText.AccountIds)] List<Guid>? accountIds = null,
        [Description(ToolText.Banks)] List<string>? banks = null,
        [Description("Only transactions with one of these tags, from list_tags. Leave out for all.")]
        List<string>? tags = null,
        [Description(ToolText.Text)] string? text = null,
        CancellationToken cancellationToken = default)
    {
        CheckedFilters filters =
            await filterCheck.CheckAsync(new AskedFilters(tags, accountIds, banks), cancellationToken);

        if (filters.Refusal is { } refusal)
        {
            return refusal;
        }

        PeriodTotals first = await TotalsAsync(firstFrom, firstTo, filters, text, cancellationToken);
        PeriodTotals second = await TotalsAsync(secondFrom, secondTo, filters, text, cancellationToken);
        List<string> tagsNamed = await filterCheck.TagsNamedAsync(text, cancellationToken);

        if (tagsNamed.Count > 0 && first.Transactions == 0 && second.Transactions == 0)
        {
            return ToolText.TagAsText(tagsNamed);
        }

        if (tagsNamed.Count > 0)
        {
            first = first with { Note = ToolText.AlsoATag(tagsNamed) };
            second = second with { Note = ToolText.AlsoATag(tagsNamed) };
        }

        DateOnly start = firstFrom < secondFrom ? firstFrom : secondFrom;
        DateOnly end = firstTo > secondTo ? firstTo : secondTo;

        return new PeriodComparison(first, second, second.MoneyIn - first.MoneyIn, second.MoneyOut - first.MoneyOut,
            pageLinks.For(ToolLinks.ReportOverTime, Filters(start, end, filters, text)));
    }

    /// <summary>
    /// What goes with a breakdown.
    /// </summary>
    /// <param name="by">What it's for each of.</param>
    /// <param name="groups">The groups found.</param>
    private static string NoteFor(SpendingGrouping by, List<SpendingGroup> groups)
    {
        if (groups.Count == 0)
        {
            return ToolText.NothingMatched;
        }

        return by == SpendingGrouping.Tag ? ToolText.TagsOverlap : ToolText.TransfersIncluded;
    }

    /// <summary>
    /// The filters a link opens the report with.
    /// </summary>
    /// <param name="from">The first day, null for no start.</param>
    /// <param name="to">The last day, null for no end.</param>
    /// <param name="filters">The tags and accounts it's narrowed to.</param>
    /// <param name="text">The text it's narrowed to, null for any.</param>
    private static TransactionFilterLink Filters(DateOnly? from, DateOnly? to, CheckedFilters filters, string? text) =>
        new()
        {
            From = from,
            To = to,
            AccountIds = filters.AccountIds ?? [],
            Tags = filters.Tags ?? [],
            Text = text
        };

    /// <summary>
    /// Money in and out over a period.
    /// </summary>
    /// <param name="from">The first day, null for no start.</param>
    /// <param name="to">The last day, null up to today.</param>
    /// <param name="filters">The tags and accounts it's narrowed to.</param>
    /// <param name="text">The text it's narrowed to, null for any.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<PeriodTotals> TotalsAsync(DateOnly? from, DateOnly? to, CheckedFilters filters, string? text,
        CancellationToken cancellationToken)
    {
        FilterTransactions filter =
            ToolFilters.For(timeProvider, from, to, filters.AccountIds, filters.Tags, text);

        decimal moneyIn = 0;
        decimal moneyOut = 0;
        int transactions = 0;

        await foreach (SpentInTimePeriodReport report in reportService
            .GetSpentInTimePeriodReportAsync(filter, cancellationToken))
        {
            moneyIn += report.TotalIn;
            moneyOut -= report.TotalOut;
            transactions += report.TotalTransactions;
        }

        return new PeriodTotals(from, to, moneyIn, moneyOut, moneyIn - moneyOut, transactions,
            pageLinks.For(ToolLinks.ReportOverTime, Filters(from, to, filters, text)))
        {
            Tags = filters.Tags,
            OnAccounts = filters.AccountNames,
            Text = string.IsNullOrWhiteSpace(text) ? null : text,
            Note = transactions == 0 ? ToolText.NothingMatched : null
        };
    }
}
