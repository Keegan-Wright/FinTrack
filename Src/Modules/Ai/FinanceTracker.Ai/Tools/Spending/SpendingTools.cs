using System.ComponentModel;
using FinanceTracker.Contracts.Reports.Account;
using FinanceTracker.Contracts.Reports.Category;
using FinanceTracker.Contracts.Reports.SpentInTimePeriod;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Ai.Tools.Spending;

/// <summary>
/// Tools for how much the user spent and received.
/// </summary>
/// <param name="reportService">Works out the totals, the same as the reports pages.</param>
/// <param name="transactionsService">Gives the user's tags and accounts.</param>
/// <param name="timeProvider">The clock, whose time zone the days are in.</param>
/// <param name="pageLinks">Makes the links to the pages its results can be checked on.</param>
public sealed class SpendingTools(IReportService reportService, ITransactionsService transactionsService,
    TimeProvider timeProvider, PageLinks pageLinks)
{
    /// <summary>
    /// Money in and out over a period.
    /// </summary>
    /// <param name="from">The first day.</param>
    /// <param name="to">The last day.</param>
    /// <param name="accountIds">Only these accounts.</param>
    /// <param name="tags">Only these tags.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>The totals, or a <see cref="ToolRefusal"/> for a tag or account the user doesn't have.</returns>
    [AiTool("get_totals")]
    [Description("Totals the money in and out over a period, optionally for some accounts or tags only. Given " +
        "several tags it counts a transaction with any of them once. Transfers between the user's own accounts aren't counted.")]
    public async Task<object> GetTotalsAsync(
        [Description("The first day, as yyyy-MM-dd. Leave out for no start.")] DateOnly? from = null,
        [Description("The last day, as yyyy-MM-dd. Leave out for up to today.")] DateOnly? to = null,
        [Description("Only these accounts, ids from list_accounts. Leave out for all.")] List<Guid>? accountIds = null,
        [Description("Only transactions with one of these tags, from list_tags. Leave out for all.")]
        List<string>? tags = null,
        CancellationToken cancellationToken = default)
    {
        CheckedFilters filters =
            await FilterCheck.CheckAsync(transactionsService, tags, accountIds, cancellationToken);
        if (filters.Refusal is { } refusal)
        {
            return refusal;
        }

        return await TotalsAsync(from, to, accountIds, filters.Tags, cancellationToken);
    }

    /// <summary>
    /// Money in and out over a period for each tag or account.
    /// </summary>
    /// <param name="by">What it's for each of.</param>
    /// <param name="from">The first day.</param>
    /// <param name="to">The last day.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    [AiTool("get_spending_breakdown")]
    [Description("Gives a period's money in and out for each tag or account, biggest spending first. Use it for " +
        "questions like what the user spends most on. A transaction counts under every tag it has, so never add " +
        "tags up. For several tags together use get_totals with all of them, which counts each transaction once.")]
    public async Task<SpendingBreakdown> GetSpendingBreakdownAsync(
        [Description("Tag or Account.")] SpendingGrouping by,
        [Description("The first day, as yyyy-MM-dd. Leave out for no start.")] DateOnly? from = null,
        [Description("The last day, as yyyy-MM-dd. Leave out for up to today.")] DateOnly? to = null,
        CancellationToken cancellationToken = default)
    {
        FilterTransactions filter = ToolFilters.For(timeProvider, from, to);
        TransactionFilterLink dates = new() { From = from, To = to };
        List<SpendingGroup> groups = [];
        string link;
        if (by == SpendingGrouping.Tag)
        {
            link = pageLinks.For(ToolLinks.ReportByTag, dates);
            await foreach (SpentInCategoryReport report in reportService
                .GetCategoryBreakdownReportAsync(filter, cancellationToken))
            {
                groups.Add(new SpendingGroup(report.Category, report.TotalIn, -report.TotalOut,
                    report.TotalTransactions));
            }
        }
        else
        {
            link = pageLinks.For(ToolLinks.ReportByAccount, dates);
            await foreach (SpentInAccountReport report in reportService
                .GetAccountBreakdownReportAsync(filter, cancellationToken))
            {
                groups.Add(new SpendingGroup(report.AccountName, report.TotalIn, -report.TotalOut,
                    report.TotalTransactions));
            }
        }

        List<SpendingGroup> biggestFirst = groups
            .OrderByDescending(static x => x.MoneyOut)
            .Take(ToolText.MostRows)
            .ToList();
        return new SpendingBreakdown(from, to, by, biggestFirst, groups.Count > ToolText.MostRows, link)
        {
            Note = NoteFor(by, groups)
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
    /// <param name="tags">Only these tags.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>The comparison, or a <see cref="ToolRefusal"/> for a tag or account the user doesn't have.</returns>
    [AiTool("compare_periods")]
    [Description("Compares money in and out between two periods, optionally for some accounts or tags only. Use " +
        "it for questions like this year against last year.")]
    public async Task<object> ComparePeriodsAsync(
        [Description("The first period's first day, as yyyy-MM-dd.")] DateOnly firstFrom,
        [Description("The first period's last day, as yyyy-MM-dd.")] DateOnly firstTo,
        [Description("The second period's first day, as yyyy-MM-dd.")] DateOnly secondFrom,
        [Description("The second period's last day, as yyyy-MM-dd.")] DateOnly secondTo,
        [Description("Only these accounts, ids from list_accounts. Leave out for all.")] List<Guid>? accountIds = null,
        [Description("Only transactions with one of these tags, from list_tags. Leave out for all.")]
        List<string>? tags = null,
        CancellationToken cancellationToken = default)
    {
        CheckedFilters filters =
            await FilterCheck.CheckAsync(transactionsService, tags, accountIds, cancellationToken);
        if (filters.Refusal is { } refusal)
        {
            return refusal;
        }

        PeriodTotals first = await TotalsAsync(firstFrom, firstTo, accountIds, filters.Tags, cancellationToken);
        PeriodTotals second = await TotalsAsync(secondFrom, secondTo, accountIds, filters.Tags, cancellationToken);
        DateOnly start = firstFrom < secondFrom ? firstFrom : secondFrom;
        DateOnly end = firstTo > secondTo ? firstTo : secondTo;
        return new PeriodComparison(first, second, second.MoneyIn - first.MoneyIn, second.MoneyOut - first.MoneyOut,
            pageLinks.For(ToolLinks.ReportOverTime, Filters(start, end, accountIds, filters.Tags)));
    }

    /// <summary>
    /// What goes with a breakdown, null for nothing.
    /// </summary>
    /// <param name="by">What it's for each of.</param>
    /// <param name="groups">The groups found.</param>
    private static string? NoteFor(SpendingGrouping by, List<SpendingGroup> groups)
    {
        if (groups.Count == 0)
        {
            return ToolText.NothingMatched;
        }

        return by == SpendingGrouping.Tag ? ToolText.TagsOverlap : null;
    }

    /// <summary>
    /// The filters a link opens the report with.
    /// </summary>
    /// <param name="from">The first day, null for no start.</param>
    /// <param name="to">The last day, null for no end.</param>
    /// <param name="accountIds">Only these accounts, null for all.</param>
    /// <param name="tags">Only these tags, null for all.</param>
    private static TransactionFilterLink Filters(DateOnly? from, DateOnly? to, List<Guid>? accountIds,
        List<string>? tags) => new()
    {
        From = from,
        To = to,
        AccountIds = accountIds ?? [],
        Tags = tags ?? []
    };

    /// <summary>
    /// Money in and out over a period.
    /// </summary>
    /// <param name="from">The first day, null for no start.</param>
    /// <param name="to">The last day, null up to today.</param>
    /// <param name="accountIds">Only these accounts, null for all.</param>
    /// <param name="tags">Only these tags, null for all.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<PeriodTotals> TotalsAsync(DateOnly? from, DateOnly? to, List<Guid>? accountIds,
        List<string>? tags, CancellationToken cancellationToken)
    {
        FilterTransactions filter = ToolFilters.For(timeProvider, from, to, accountIds, tags);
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
            pageLinks.For(ToolLinks.ReportOverTime, Filters(from, to, accountIds, tags)))
        {
            Tags = tags,
            Note = transactions == 0 ? ToolText.NothingMatched : null
        };
    }
}
