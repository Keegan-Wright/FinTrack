using FinanceTracker.Contracts.OtherApps;

namespace FinanceTracker.Client.Components.OtherApps;

/// <summary>
/// Words for moving to and from other apps.
/// </summary>
public static class OtherAppText
{
    /// <summary>
    /// The files another app's export can be, by their usual endings.
    /// </summary>
    public const string Accept = ".zip,.csv,.tsv,.txt";

    /// <summary>
    /// How to use the file in the app it's for, a step each.
    /// </summary>
    /// <param name="app">The app.</param>
    public static IReadOnlyList<string> Steps(OtherApp app) => app switch
    {
        OtherApp.Actual =>
        [
            "In Actual, close the budget you have open to see your files.",
            "Choose Import file, then Actual, and pick the zip as it is."
        ],
        OtherApp.Firefly =>
        [
            "Unzip the file, then add the accounts in accounts.csv and the budgets in budgets.csv to Firefly III.",
            "In its Data Importer, import transactions.csv along with configuration.json.",
            "Add the rules in rules.csv by hand, as Firefly III can't import them."
        ],
        _ =>
        [
            "Unzip the file, then add each account to YNAB as an unlinked one with a balance of 0.",
            "In each account, choose File import and pick the CSV with its name.",
            "Set up the budgets in budgets.csv by hand, as YNAB can't import them. It has no rules, so rules.csv is " +
            "only for reference."
        ]
    };

    /// <summary>
    /// What goes, e.g. 3 accounts, 1,204 transactions, 5 budgets and 8 rules.
    /// </summary>
    /// <param name="summary">What goes.</param>
    public static string Going(AppExportSummary summary)
    {
        ArgumentNullException.ThrowIfNull(summary);

        return $"{Count(summary.AccountCount, "account")}, {Count(summary.TransactionCount, "transaction")}, " +
               $"{Count(summary.BudgetCount, "budget")} and {Count(summary.RuleCount, "rule")}";
    }

    /// <summary>
    /// One of the export's accounts, e.g. 34 transactions, 1 Nov 2026 to 30 Nov 2026.
    /// </summary>
    /// <param name="account">The account.</param>
    public static string Holds(AppImportAccount account)
    {
        ArgumentNullException.ThrowIfNull(account);

        string count = Count(account.TransactionCount, "transaction");

        if (account.From is null)
        {
            return count;
        }

        if (account.From == account.To)
        {
            return $"{count}, {account.From:d MMM yyyy}";
        }

        return $"{count}, {account.From:d MMM yyyy} to {account.To:d MMM yyyy}";
    }

    /// <summary>
    /// What comes into the account chosen, e.g. 20 new, 14 already here, 9 of them given tags or notes.
    /// </summary>
    /// <param name="account">The account.</param>
    public static string Coming(AppImportAccount account)
    {
        ArgumentNullException.ThrowIfNull(account);

        List<string> parts = [];

        if (account.NewCount > 0)
        {
            parts.Add($"{account.NewCount:N0} new");
        }

        if (account.PossiblyHereCount > 0)
        {
            parts.Add($"{account.PossiblyHereCount:N0} possibly here");
        }

        if (account.AlreadyHereCount > 0)
        {
            parts.Add($"{account.AlreadyHereCount:N0} already here");
        }

        if (account.TaggedCount > 0)
        {
            parts.Add($"{account.TaggedCount:N0} of them given tags or notes");
        }

        if (parts.Count == 0)
        {
            return "Nothing to bring over";
        }

        return string.Join(", ", parts);
    }

    /// <summary>
    /// What was brought over, e.g. 34 transactions, 5 tags and 2 rules brought over.
    /// </summary>
    /// <param name="result">What it did.</param>
    public static string BroughtOver(AppImportResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        List<string> parts = [];
        AddCount(parts, result.Added, "transaction");
        AddCount(parts, result.Tags, "tag");
        AddCount(parts, result.Budgets, "budget");
        AddCount(parts, result.Rules, "rule");

        string tagged = result.Tagged == 1
            ? "1 transaction already here updated"
            : $"{result.Tagged:N0} transactions already here updated";

        if (parts.Count == 0)
        {
            return tagged;
        }

        string added = $"{Joined(parts)} brought over";

        if (result.Tagged == 0)
        {
            return added;
        }

        return $"{added}, {tagged}";
    }

    /// <summary>
    /// How many of something, e.g. 1 budget or 1,204 transactions.
    /// </summary>
    /// <param name="count">How many.</param>
    /// <param name="one">What one is called.</param>
    public static string Count(int count, string one)
    {
        if (count == 1)
        {
            return $"1 {one}";
        }

        return $"{count:N0} {one}s";
    }

    /// <summary>
    /// Adds how many there are, when there are any.
    /// </summary>
    /// <param name="parts">The parts so far.</param>
    /// <param name="count">How many.</param>
    /// <param name="one">What one is called.</param>
    private static void AddCount(List<string> parts, int count, string one)
    {
        if (count > 0)
        {
            parts.Add(Count(count, one));
        }
    }

    /// <summary>
    /// A list in words, e.g. one, two and three.
    /// </summary>
    /// <param name="parts">What's in it, at least one.</param>
    private static string Joined(List<string> parts)
    {
        if (parts.Count == 1)
        {
            return parts[0];
        }

        return $"{string.Join(", ", parts[..^1])} and {parts[^1]}";
    }
}
