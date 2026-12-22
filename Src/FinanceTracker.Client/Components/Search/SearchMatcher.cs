using System.Globalization;
using FinanceTracker.Contracts.Search;
using FinanceTracker.Contracts.Transactions;
using MudBlazor;

namespace FinanceTracker.Client.Components.Search;

/// <summary>
/// Finds pages and named things for what's typed into search, in the browser. Case and accents are ignored. Those
/// starting with it come first, then those with a word starting with it, then any containing it.
/// </summary>
public static class SearchMatcher
{
    /// <summary>
    /// The most pages shown.
    /// </summary>
    public const int MostPages = 5;

    /// <summary>
    /// The most named things shown.
    /// </summary>
    public const int MostNames = 8;

    private const CompareOptions Loose = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;

    /// <summary>
    /// The pages matching <paramref name="query"/> by title or keyword, none for nothing typed.
    /// </summary>
    /// <param name="query">What's typed.</param>
    /// <param name="isAdmin">Whether the user sees admin pages.</param>
    public static List<SearchResult> Pages(string query, bool isAdmin)
    {
        string trimmed = query.Trim();

        if (trimmed.Length == 0)
        {
            return [];
        }

        return AppPages.All
            .Where(x => isAdmin || !x.AdminOnly)
            .Select(x => (Page: x, Rank: PageRank(x, trimmed)))
            .Where(static x => x.Rank is not null)
            .OrderBy(static x => x.Rank)
            .Take(MostPages)
            .Select(static x => new SearchResult(x.Page.Title, "Page", x.Page.Icon, x.Page.Href))
            .ToList();
    }

    /// <summary>
    /// The named things matching <paramref name="query"/>, none for nothing typed.
    /// </summary>
    /// <param name="names">Everything the user can see by name.</param>
    /// <param name="query">What's typed.</param>
    public static List<SearchResult> Names(IReadOnlyList<SearchName> names, string query)
    {
        ArgumentNullException.ThrowIfNull(names);
        string trimmed = query.Trim();

        if (trimmed.Length == 0)
        {
            return [];
        }

        return names
            .Select(x => (Name: x, Rank: Rank(x.Name, trimmed)))
            .Where(static x => x.Rank is not null)
            .OrderBy(static x => x.Rank)
            .ThenBy(static x => x.Name.Name, StringComparer.CurrentCultureIgnoreCase)
            .Take(MostNames)
            .Select(static x => ToResult(x.Name))
            .ToList();
    }

    /// <summary>
    /// Where the transactions page lists what matches <paramref name="query"/>.
    /// </summary>
    /// <param name="query">What's typed.</param>
    public static string AllTransactions(string query) =>
        "Transactions" + new TransactionFilterLink { Text = query.Trim() }.Write();

    /// <summary>
    /// Where the transactions page shows <paramref name="transaction"/>, those on its day with its description.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    public static string Transaction(Transaction transaction)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        DateOnly day = DateOnly.FromDateTime(transaction.TransactionTime);

        return "Transactions" + new TransactionFilterLink
        {
            Text = transaction.Description,
            From = day,
            To = day,
            AccountIds = [transaction.AccountId]
        }.Write();
    }

    /// <summary>
    /// A named thing as a result, opening its page. Accounts, tags and saved views open the transactions page
    /// filtered to them, and documents the Documents page, as they have no page of their own.
    /// </summary>
    /// <param name="name">The thing.</param>
    private static SearchResult ToResult(SearchName name) => name.Kind switch
    {
        SearchNameKind.Account => new SearchResult(name.Name, "Account", Icons.Material.Outlined.AccountBalance,
            "Transactions" + new TransactionFilterLink { AccountIds = [name.Id] }.Write()),
        SearchNameKind.Tag => new SearchResult(name.Name, "Tag", Icons.Material.Outlined.Sell,
            "Transactions" + new TransactionFilterLink { Tags = [name.Name] }.Write()),
        SearchNameKind.Budget => new SearchResult(name.Name, "Budget",
            Icons.Material.Outlined.AccountBalanceWallet, "Budgets"),
        SearchNameKind.SavingsGoal => new SearchResult(name.Name, "Savings goal", Icons.Material.Outlined.Savings,
            "SavingsGoals"),
        SearchNameKind.Bill => new SearchResult(name.Name, "Bill", Icons.Material.Outlined.EventRepeat, "Bills"),
        SearchNameKind.Debt => new SearchResult(name.Name, "Debt", Icons.Material.Outlined.CreditScore,
            $"Debts/{name.Id}"),
        SearchNameKind.HouseholdMember => new SearchResult(name.Name, "Household member",
            Icons.Material.Outlined.People, "HouseholdMembers"),
        SearchNameKind.Rule => new SearchResult(name.Name, "Rule", Icons.Material.Outlined.Rule, $"Rules/{name.Id}"),
        SearchNameKind.SavedView => new SearchResult(name.Name, "Saved view", Icons.Material.Outlined.Bookmarks,
            $"Transactions?view={name.Id}{name.Link}"),
        SearchNameKind.Asset => new SearchResult(name.Name, "Asset", Icons.Material.Outlined.Home,
            $"Assets/{name.Id}"),
        SearchNameKind.Document => new SearchResult(name.Name, DocumentKind(name), Icons.Material.Outlined.Description,
            "Documents"),
        _ => throw new ArgumentOutOfRangeException(nameof(name), name.Kind, "A kind search can't open.")
    };

    /// <summary>
    /// What a document is, with the transaction it's kept with, e.g. <c>Document · Corner shop</c>.
    /// </summary>
    /// <param name="name">The document.</param>
    private static string DocumentKind(SearchName name)
    {
        if (string.IsNullOrWhiteSpace(name.Detail))
        {
            return "Document";
        }

        return $"Document · {name.Detail}";
    }

    /// <summary>
    /// How well a page matches, by its title first and its keywords after, null for not at all.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="query">What's typed, trimmed.</param>
    private static int? PageRank(AppPage page, string query)
    {
        if (Rank(page.Title, query) is { } titleRank)
        {
            return titleRank;
        }

        bool keyword = page.Keywords.Any(x => Rank(x, query) is not null);

        if (keyword)
        {
            return 3;
        }

        return null;
    }

    /// <summary>
    /// How well <paramref name="text"/> matches. 0 when it starts with the query, 1 when a word in it does, 2 when
    /// it contains it, and null when it doesn't.
    /// </summary>
    /// <param name="text">A title or name.</param>
    /// <param name="query">What's typed, trimmed.</param>
    private static int? Rank(string text, string query)
    {
        CompareInfo compare = CultureInfo.CurrentCulture.CompareInfo;
        int at = compare.IndexOf(text, query, Loose);

        if (at < 0)
        {
            return null;
        }

        if (at == 0)
        {
            return 0;
        }

        if (char.IsWhiteSpace(text[at - 1]))
        {
            return 1;
        }

        return 2;
    }
}
