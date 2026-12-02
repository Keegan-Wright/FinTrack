using System.ComponentModel;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Infrastructure.Common.Accounts;

namespace FinanceTracker.Ai.Tools.Transactions;

/// <summary>
/// Tools for finding single transactions.
/// </summary>
/// <param name="transactionsService">Reads the user's transactions, the same as the transactions page.</param>
/// <param name="accountReader">Reads the accounts.</param>
/// <param name="filterCheck">Checks the tags, accounts and banks asked for.</param>
/// <param name="timeProvider">The clock, whose time zone the days are in.</param>
/// <param name="pageLinks">Makes the links to the pages its results can be checked on.</param>
public sealed class TransactionTools(ITransactionsService transactionsService, IAccountReader accountReader,
    IFilterCheck filterCheck, TimeProvider timeProvider, PageLinks pageLinks)
{
    /// <summary>
    /// How many transactions a search returns when the model doesn't say.
    /// </summary>
    private const int DefaultLimit = 20;

    /// <summary>
    /// Finds transactions, newest first.
    /// </summary>
    /// <param name="text">Text to look for.</param>
    /// <param name="from">The first day.</param>
    /// <param name="to">The last day.</param>
    /// <param name="accountIds">Only these accounts.</param>
    /// <param name="banks">Only accounts with these banks.</param>
    /// <param name="tags">Only these tags.</param>
    /// <param name="direction">Only money in or out.</param>
    /// <param name="minAmount">Only this much or more.</param>
    /// <param name="maxAmount">Only this much or less.</param>
    /// <param name="limit">How many to return at most.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>The transactions, or a <see cref="ToolRefusal"/> for a tag, account or bank the user doesn't
    /// have.</returns>
    [AiTool("search_transactions")]
    [Description("Finds the user's transactions, newest first. Use it to look at single payments, such as the " +
        "last time they paid someone. For totals use get_totals, which counts every transaction rather than a few.")]
    public async Task<object> SearchTransactionsAsync(
        [Description(ToolText.Text)] string? text = null,
        [Description("The first day, as yyyy-MM-dd. Leave out for no start.")] DateOnly? from = null,
        [Description("The last day, as yyyy-MM-dd. Leave out for up to today.")] DateOnly? to = null,
        [Description(ToolText.AccountIds)] List<Guid>? accountIds = null,
        [Description(ToolText.Banks)] List<string>? banks = null,
        [Description("Only transactions with one of these tags, from list_tags. Leave out for all.")]
        List<string>? tags = null,
        [Description("In or Out, for only money received or only money spent. Leave out for both.")]
        MoneyDirection? direction = null,
        [Description("Only amounts of this much or more, ignoring direction, such as 50. Leave out for any.")]
        decimal? minAmount = null,
        [Description("Only amounts of this much or less, ignoring direction, such as 100. Leave out for any.")]
        decimal? maxAmount = null,
        [Description("How many to return, 1 to 50. Defaults to 20.")] int limit = DefaultLimit,
        CancellationToken cancellationToken = default)
    {
        CheckedFilters checkedFilters =
            await filterCheck.CheckAsync(new AskedFilters(tags, accountIds, banks), cancellationToken);
        if (checkedFilters.Refusal is { } refusal)
        {
            return refusal;
        }

        TransactionReader reader = new(timeProvider, (await accountReader.GetAccountsAsync(cancellationToken))
            .ToDictionary(static x => x.Id));
        int take = Math.Clamp(limit, 1, ToolText.MostRows);
        FilterTransactions filter =
            ToolFilters.For(timeProvider, from, to, checkedFilters.AccountIds, checkedFilters.Tags, text);
        List<TransactionFound> found = [];
        bool more = false;
        await foreach (Transaction transaction in transactionsService
            .GetAllTransactionsAsync(filter, cancellationToken))
        {
            if (!Moved(transaction.Amount, direction) || !IsBetween(transaction.Amount, minAmount, maxAmount))
            {
                continue;
            }

            if (found.Count == take)
            {
                more = true;
                break;
            }

            found.Add(reader.Read(transaction));
        }

        List<string> tagsNamed = await filterCheck.TagsNamedAsync(text, cancellationToken);
        if (tagsNamed.Count > 0 && found.Count == 0)
        {
            return ToolText.TagAsText(tagsNamed);
        }

        TransactionFilterLink filters = new()
        {
            From = from,
            To = to,
            AccountIds = checkedFilters.AccountIds ?? [],
            Tags = checkedFilters.Tags ?? [],
            Text = text
        };
        string note = found.Count == 0 ? ToolText.NothingMatched : ToolText.FromBanks;
        if (tagsNamed.Count > 0)
        {
            note = $"{ToolText.AlsoATag(tagsNamed)} {note}";
        }

        return new TransactionSearch(found, more, note, pageLinks.For(ToolLinks.Transactions, filters))
        {
            Period = ToolText.Period(from, to),
            OnAccounts = checkedFilters.AccountNames
        };
    }

    /// <summary>
    /// Whether an amount moved the way asked for.
    /// </summary>
    /// <param name="amount">The amount, negative for money out.</param>
    /// <param name="direction">The way, null for either.</param>
    private static bool Moved(decimal amount, MoneyDirection? direction) => direction switch
    {
        MoneyDirection.In => amount > 0,
        MoneyDirection.Out => amount < 0,
        _ => true
    };

    /// <summary>
    /// Whether an amount, without its sign, is between two others.
    /// </summary>
    /// <param name="amount">The amount.</param>
    /// <param name="least">The least, null for none.</param>
    /// <param name="most">The most, null for none.</param>
    private static bool IsBetween(decimal amount, decimal? least, decimal? most)
    {
        decimal size = Math.Abs(amount);
        return (least is null || size >= least) && (most is null || size <= most);
    }
}
