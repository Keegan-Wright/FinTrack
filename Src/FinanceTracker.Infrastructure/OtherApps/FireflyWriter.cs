using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Rules;

namespace FinanceTracker.Infrastructure.OtherApps;

/// <summary>
/// Writes the transactions for Firefly III's Data Importer, with the configuration that tells it what each column
/// is. The importer takes nothing else, so accounts, budgets and rules are files to set them up from, the last two in
/// the layout Firefly III exports them in.
/// </summary>
internal static class FireflyWriter
{
    /// <summary>
    /// The transactions' columns with what each is to the importer.
    /// </summary>
    private static readonly (string Name, string Role)[] Columns =
    [
        ("date", "date_transaction"), ("amount", "amount"), ("currency", "currency-code"),
        ("description", "description"), ("account", "account-name"), ("other_account", "opposing-name"),
        ("category", "category-name"), ("budget", "budget-name"), ("tags", "tags-comma"), ("notes", "note"),
        ("external_id", "external-id")
    ];

    private static readonly string[] BudgetHeader =
        ["user_id", "budget_id", "name", "active", "order", "start_date", "end_date", "currency_code", "amount"];

    private static readonly string[] RuleHeader =
    [
        "user_id", "rule_id", "row_contains", "created_at", "updated_at", "group_id", "group_title", "title",
        "description", "order", "active", "stop_processing", "strict", "trigger_type", "trigger_value",
        "trigger_order", "trigger_active", "trigger_stop_processing", "action_type", "action_value", "action_order",
        "action_active", "action_stop_processing"
    ];

    /// <summary>
    /// The zip of files.
    /// </summary>
    /// <param name="data">What goes in it.</param>
    /// <param name="today">Today, for this month's budgets.</param>
    public static byte[] Write(AppData data, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(data);

        return AppCsv.Zip(zip =>
        {
            AppCsv.Add(zip, "transactions.csv", Columns.Select(static x => x.Name).ToArray(),
                data.Accounts.SelectMany(x => x.Transactions.SelectMany(y => Lines(x, y, data.Budgets))));

            WriteConfiguration(zip);

            AppCsv.Add(zip, "accounts.csv", ["name", "currency_code", "opening_balance", "opening_balance_date"],
                data.Accounts.Select(x => new object?[]
                {
                    x.Name, x.Currency, x.StartingBalance, OpenedOn(x, today)
                }));

            string? currency = data.Accounts.GroupBy(static x => x.Currency).MaxBy(static x => x.Count())?.Key;
            BudgetMonth month = BudgetMonth.Of(today);

            AppCsv.Add(zip, "budgets.csv", BudgetHeader, data.Budgets.Select((x, index) => new object?[]
            {
                1, index + 1, x.Name, 1, index + 1, month.FirstDay, month.Next.FirstDay.AddDays(-1), currency,
                x.MonthlyLimit
            }));

            AppCsv.Add(zip, "rules.csv", RuleHeader, data.Rules.SelectMany(RuleLines));
        });
    }

    /// <summary>
    /// The day before an account's first transaction, when its opening balance is.
    /// </summary>
    /// <param name="account">The account.</param>
    /// <param name="today">Today, for one without any.</param>
    private static DateOnly OpenedOn(AppAccount account, DateOnly today)
    {
        if (account.Transactions.Count == 0)
        {
            return today;
        }

        return account.Transactions[0].Date.AddDays(-1);
    }

    /// <summary>
    /// A transaction's lines, one for each part when it's split. Firefly III keeps a transfer once, so only the half
    /// leaving is written.
    /// </summary>
    /// <param name="account">Its account.</param>
    /// <param name="transaction">The transaction.</param>
    /// <param name="budgets">The budgets, to say which it's under.</param>
    private static IEnumerable<object?[]> Lines(AppAccount account, AppTransaction transaction,
        List<AppBudget> budgets)
    {
        if (transaction.TransferAccount is not null && transaction.Amount > 0)
        {
            yield break;
        }

        string otherAccount = transaction.TransferAccount ?? transaction.Payee ?? transaction.Description;

        if (transaction.Parts.Count == 0)
        {
            yield return Line(account, transaction, budgets, otherAccount, transaction.Amount, transaction.Description,
                transaction.Tags, transaction.Note, transaction.Id.ToString());

            yield break;
        }

        for (int index = 0; index < transaction.Parts.Count; index++)
        {
            AppPart part = transaction.Parts[index];
            List<string> tags = part.Tag is null ? [] : [part.Tag];
            string number = (index + 1).ToString(CultureInfo.InvariantCulture);

            yield return Line(account, transaction, budgets, otherAccount, part.Amount,
                $"{transaction.Description} ({number} of {transaction.Parts.Count})", tags,
                part.Note ?? transaction.Note, $"{transaction.Id}-{number}");
        }
    }

    /// <summary>
    /// One line. Its first tag is its category and the rest are tags, and only spending has a budget.
    /// </summary>
    /// <param name="account">Its account.</param>
    /// <param name="transaction">The transaction it's for.</param>
    /// <param name="budgets">The budgets.</param>
    /// <param name="otherAccount">Who it was with.</param>
    /// <param name="amount">Its amount.</param>
    /// <param name="description">Its description.</param>
    /// <param name="tags">Its tags.</param>
    /// <param name="note">Its note, null for none.</param>
    /// <param name="id">Its id, so importing the file again brings nothing in twice.</param>
    private static object?[] Line(AppAccount account, AppTransaction transaction, List<AppBudget> budgets,
        string otherAccount, decimal amount, string description, List<string> tags, string? note, string id)
    {
        string? budget = null;

        if (amount < 0 && transaction.TransferAccount is null)
        {
            budget = budgets.Find(x => x.Covers(tags, account.Name))?.Name;
        }

        // A comma would make two tags of one
        string otherTags = string.Join(',', tags.Skip(1).Select(static x => x.Replace(',', ' ')));

        return
        [
            transaction.Date, amount, transaction.Currency, description, account.Name, otherAccount,
            tags.FirstOrDefault(), budget, otherTags, note, id
        ];
    }

    /// <summary>
    /// Writes the importer's configuration, so no columns have to be chosen by hand.
    /// </summary>
    /// <param name="zip">The zip.</param>
    private static void WriteConfiguration(ZipArchive zip)
    {
        string configuration = JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["version"] = 3,
            ["flow"] = "file",
            ["content_type"] = "csv",
            ["date"] = "Y-m-d",
            ["delimiter"] = "comma",
            ["headers"] = true,
            ["default_account"] = 1,
            ["rules"] = false,
            ["skip_form"] = false,
            ["add_import_tag"] = true,
            ["roles"] = Columns.Select(static x => x.Role),
            ["do_mapping"] = Columns.Select(static _ => false),
            ["mapping"] = new Dictionary<string, object>(),
            ["conversion"] = false,
            ["duplicate_detection_method"] = "cell",
            ["unique_column_index"] = Columns.Length - 1,
            ["unique_column_type"] = "external-id",
            ["ignore_duplicate_lines"] = false,
            ["ignore_duplicate_transactions"] = false
        });

        using StreamWriter writer = new(zip.CreateEntry("configuration.json").Open());
        writer.Write(configuration);
    }

    /// <summary>
    /// A rule's lines, its own then one for each trigger and action.
    /// </summary>
    /// <param name="rule">The rule.</param>
    /// <param name="index">Where it is among them, counted from 0.</param>
    private static IEnumerable<object?[]> RuleLines(AppRule rule, int index)
    {
        int id = index + 1;

        yield return
        [
            1, id, "rule", null, null, 1, "FinTrack", rule.Name, null, id, rule.IsEnabled ? 1 : null,
            rule.StopProcessing ? 1 : null, rule.MatchMode == RuleMatchMode.All ? 1 : null, null, null, null, null,
            null, null, null, null, null, null
        ];

        int order = 0;

        foreach ((string type, string value) in rule.Conditions.SelectMany(Triggers))
        {
            order++;

            yield return
            [
                1, id, "trigger", null, null, null, null, null, null, null, null, null, null, type, value, order, 1,
                null, null, null, null, null, null
            ];
        }

        order = 0;

        foreach ((string type, string? value) in Actions(rule))
        {
            order++;

            yield return
            [
                1, id, "action", null, null, null, null, null, null, null, null, null, null, null, null, null, null,
                null, type, value, order, 1, null
            ];
        }
    }

    /// <summary>
    /// A condition's triggers. An amount's are at least and at most, so between two is one of each.
    /// </summary>
    /// <param name="condition">The condition.</param>
    private static IEnumerable<(string Type, string Value)> Triggers(AppRuleCondition condition)
    {
        switch (condition.Field)
        {
            case RuleField.Account:
                yield return ("account_is", condition.Value);
                break;
            case RuleField.Type:
                bool isMoneyOut = string.Equals(condition.Value, nameof(TransactionType.Debit),
                    StringComparison.OrdinalIgnoreCase);

                yield return ("transaction_type", isMoneyOut ? "withdrawal" : "deposit");
                break;
            case RuleField.Amount:
                AmountRange range = AmountRange.Of(condition);

                if (range.Low == range.High)
                {
                    yield return ("amount_is", Text(range.Low!.Value));
                    break;
                }

                if (range.Low is not null)
                {
                    yield return ("amount_more", Text(range.Low.Value));
                }

                if (range.High is not null)
                {
                    yield return ("amount_less", Text(range.High.Value));
                }

                break;
            default:
                yield return (DescriptionTrigger(condition.Operator), condition.Value);
                break;
        }
    }

    /// <summary>
    /// The trigger for how a description is compared.
    /// </summary>
    /// <param name="operator">How it's compared.</param>
    private static string DescriptionTrigger(RuleOperator @operator) => @operator switch
    {
        RuleOperator.Contains => "description_contains",
        RuleOperator.StartsWith => "description_starts",
        RuleOperator.EndsWith => "description_ends",
        _ => "description_is"
    };

    /// <summary>
    /// A rule's actions, its first tag the category as the transactions' are.
    /// </summary>
    /// <param name="rule">The rule.</param>
    private static IEnumerable<(string Type, string? Value)> Actions(AppRule rule)
    {
        bool hasCategory = false;

        foreach (AppRuleAction action in rule.Actions)
        {
            if (action.Type != RuleActionType.AddTag)
            {
                yield return ("set_notes", action.Text);
                continue;
            }

            yield return (hasCategory ? "add_tag" : "set_category", action.Text);
            hasCategory = true;
        }
    }

    /// <summary>
    /// An amount as Firefly III writes it, e.g. 12.50.
    /// </summary>
    /// <param name="amount">The amount.</param>
    private static string Text(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);
}
