using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;
using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Rules;
using Microsoft.Data.Sqlite;

namespace FinanceTracker.Infrastructure.OtherApps;

/// <summary>
/// Writes a budget file Actual Budget imports as its own, with the accounts, transactions, budgets and rules in it.
/// A transaction there has one category, the budget covering several tags or the tag itself, and its other tags go in
/// its notes as Actual's own tags. The budget is a tracking one, limits on spending as FinTrack's are, rather than
/// envelopes money is put in.
/// </summary>
internal sealed class ActualWriter
{
    /// <summary>
    /// How far apart things are put in a list, so more fit between.
    /// </summary>
    private const int SortStep = 16384;

    private readonly SqliteConnection _database;
    private readonly AppData _data;
    private readonly DateOnly _today;
    private readonly Dictionary<string, string> _accountIds = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _transferPayeeIds = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _payeeIds = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _categoryIds = new(StringComparer.Ordinal);

    /// <param name="database">The file being written.</param>
    /// <param name="data">What goes in it.</param>
    /// <param name="today">Today.</param>
    private ActualWriter(SqliteConnection database, AppData data, DateOnly today)
    {
        _database = database;
        _data = data;
        _today = today;
    }

    /// <summary>
    /// The zip Actual imports.
    /// </summary>
    /// <param name="data">What goes in it.</param>
    /// <param name="today">Today, the last month budgets are written for.</param>
    public static byte[] Write(AppData data, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(data);

        using SqliteConnection connection = MemoryDatabase.Create();

        using (SqliteTransaction transaction = connection.BeginTransaction())
        {
            new ActualWriter(connection, data, today).WriteAll();
            transaction.Commit();
        }

        // Actual gives it an id of its own, and a clock of its own when told to
        string metadata = JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["id"] = $"FinTrack-{today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}",
            ["budgetName"] = "FinTrack",
            ["budgetType"] = "report",
            ["resetClock"] = true
        });

        using MemoryStream file = new();

        using (ZipArchive zip = new(file, ZipArchiveMode.Create, leaveOpen: true))
        {
            using (Stream entry = zip.CreateEntry("db.sqlite").Open())
            {
                entry.Write(MemoryDatabase.Save(connection));
            }

            using StreamWriter writer = new(zip.CreateEntry("metadata.json").Open());
            writer.Write(metadata);
        }

        return file.ToArray();
    }

    /// <summary>
    /// Fills the file.
    /// </summary>
    private void WriteAll()
    {
        Run(ActualSchema.Create);

        foreach (long migration in ActualSchema.Migrations)
        {
            Insert("__migrations__", ("id", migration));
        }

        WriteAccounts();
        WriteCategories();
        WriteTransactions();
        WriteBudgets();
        WriteRules();
    }

    /// <summary>
    /// Writes the accounts, each with the payee that stands for a transfer to or from it.
    /// </summary>
    private void WriteAccounts()
    {
        int order = 0;

        foreach (AppAccount account in _data.Accounts)
        {
            order += SortStep;
            string id = account.Id.ToString();
            _accountIds.Add(account.Name, id);
            Insert("accounts", ("id", id), ("name", account.Name), ("sort_order", order));
            _transferPayeeIds.Add(account.Name, WritePayee("", id));
        }
    }

    /// <summary>
    /// Writes a category for every tag in use, those only ever on money in with Actual's income.
    /// </summary>
    private void WriteCategories()
    {
        string incomeGroup = WriteGroup("Income", isIncome: true, SortStep);
        string spendingGroup = WriteGroup("Spending", isIncome: false, SortStep * 2);
        WriteCategory(AppBalances.Starting, incomeGroup, isIncome: true);

        HashSet<string> spending = _data.Budgets.Select(static x => x.Tags)
            .Where(static x => x.Count > 0)
            .Select(CategoryOf)
            .OfType<string>()
            .ToHashSet(StringComparer.Ordinal);

        HashSet<string> income = new(StringComparer.Ordinal);

        foreach (AppTransaction transaction in _data.Accounts.SelectMany(static x => x.Transactions))
        {
            HashSet<string> side = transaction.Amount > 0 ? income : spending;

            foreach (AppPart part in PartsOf(transaction))
            {
                if (part.Tag is not null)
                {
                    side.Add(part.Tag);
                }
            }
        }

        List<string> fromRules = _data.Rules
            .SelectMany(static x => x.Actions)
            .Where(static x => x.Type == RuleActionType.AddTag)
            .Select(x => CategoryOf([x.Text!])!)
            .ToList();

        spending.UnionWith(fromRules.Where(x => !income.Contains(x)));
        income.ExceptWith(spending);

        foreach (string name in spending.Order(StringComparer.CurrentCultureIgnoreCase))
        {
            WriteCategory(name, spendingGroup, isIncome: false);
        }

        foreach (string name in income.Order(StringComparer.CurrentCultureIgnoreCase))
        {
            WriteCategory(name, incomeGroup, isIncome: true);
        }
    }

    /// <summary>
    /// Writes a group of categories.
    /// </summary>
    /// <param name="name">Its name.</param>
    /// <param name="isIncome">Whether it's Actual's income group, which there has to be one of.</param>
    /// <param name="order">Where it is in the list.</param>
    /// <returns>Its id.</returns>
    private string WriteGroup(string name, bool isIncome, int order)
    {
        string id = NewId();
        Insert("category_groups", ("id", id), ("name", name), ("is_income", isIncome ? 1 : 0), ("sort_order", order));

        return id;
    }

    /// <summary>
    /// Writes a category.
    /// </summary>
    /// <param name="name">Its name.</param>
    /// <param name="groupId">Its group.</param>
    /// <param name="isIncome">Whether it's for money in.</param>
    private void WriteCategory(string name, string groupId, bool isIncome)
    {
        // A tag that's named as Actual's own is that one
        if (_categoryIds.ContainsKey(name))
        {
            return;
        }

        string id = NewId();
        _categoryIds.Add(name, id);

        Insert("categories", ("id", id), ("name", name), ("is_income", isIncome ? 1 : 0), ("cat_group", groupId),
            ("sort_order", _categoryIds.Count * SortStep));

        Insert("category_mapping", ("id", id), ("transferId", id));
    }

    /// <summary>
    /// Writes each account's transactions, after one that brings it to its balance.
    /// </summary>
    private void WriteTransactions()
    {
        int order = 0;

        foreach (AppAccount account in _data.Accounts)
        {
            string accountId = _accountIds[account.Name];

            if (account.StartingBalance is { } balance && balance != 0)
            {
                DateOnly first = account.Transactions.Count > 0 ? account.Transactions[0].Date : _today;

                Insert("transactions", ("id", NewId()), ("acct", accountId), ("amount", Pence(balance)),
                    ("description", PayeeId(AppBalances.Starting)), ("date", DayNumber(first)),
                    ("category", _categoryIds[AppBalances.Starting]), ("starting_balance_flag", 1),
                    ("sort_order", order));
            }

            foreach (AppTransaction transaction in account.Transactions)
            {
                order++;
                WriteTransaction(transaction, accountId, order);
            }
        }
    }

    /// <summary>
    /// Writes a transaction, with a row for each part when it's split.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="accountId">Its account.</param>
    /// <param name="order">Where it is among its day's.</param>
    private void WriteTransaction(AppTransaction transaction, string accountId, int order)
    {
        string id = transaction.Id.ToString();
        bool isSplit = transaction.Parts.Count > 0;
        List<AppPart> parts = PartsOf(transaction);
        string payeeId = PayeeId(transaction.Payee ?? transaction.Description);
        string? category = null;
        string? note = transaction.Note;

        if (transaction.TransferAccount is not null)
        {
            payeeId = _transferPayeeIds[transaction.TransferAccount];
        }

        if (!isSplit)
        {
            // A transfer between accounts has no category in Actual, so its tags are all in its notes
            category = transaction.TransferAccount is null ? parts[0].Tag : null;
            note = AppTags.Append(note, transaction.Tags.Where(x => x != category));
        }

        int day = DayNumber(transaction.Date);

        Insert("transactions", ("id", id), ("isParent", isSplit ? 1 : 0), ("acct", accountId),
            ("amount", Pence(transaction.Amount)), ("description", payeeId), ("notes", note), ("date", day),
            ("category", CategoryId(category)), ("imported_description", transaction.Description),
            ("financial_id", id), ("transferred_id", transaction.PartnerId?.ToString()), ("sort_order", order));

        if (!isSplit)
        {
            return;
        }

        for (int index = 0; index < parts.Count; index++)
        {
            string? tag = transaction.Parts[index].Tag;
            List<string> otherTags = [];

            if (tag is not null && tag != parts[index].Tag)
            {
                otherTags.Add(tag);
            }

            Insert("transactions", ("id", NewId()), ("isChild", 1), ("parent_id", id), ("acct", accountId),
                ("amount", Pence(parts[index].Amount)), ("description", payeeId),
                ("notes", AppTags.Append(parts[index].Note, otherTags)), ("date", day),
                ("category", CategoryId(parts[index].Tag)), ("sort_order", -index));
        }
    }

    /// <summary>
    /// Writes what each budget allowed every month from its first to this one.
    /// </summary>
    private void WriteBudgets()
    {
        BudgetMonth current = BudgetMonth.Of(_today);

        foreach (AppBudget budget in _data.Budgets.Where(static x => x.Tags.Count > 0))
        {
            string categoryId = _categoryIds[CategoryOf(budget.Tags)!];
            int carryOver = budget.Rollover == RolloverMode.None ? 0 : 1;

            for (BudgetMonth month = budget.Limits[0].Month; month <= current; month = month.Next)
            {
                int number = (month.Year * 100) + month.Month;

                Insert("reflect_budgets", ("id", $"{number}-{categoryId}"), ("month", number),
                    ("category", categoryId), ("amount", Pence(budget.LimitIn(month))), ("carryover", carryOver));
            }
        }
    }

    /// <summary>
    /// Writes the rules. The table's column for needing any condition came later, so a rule that does is written as
    /// one for each condition.
    /// </summary>
    private void WriteRules()
    {
        foreach (AppRule rule in _data.Rules)
        {
            string actions = JsonSerializer.Serialize(rule.Actions.Select(ToActual));

            foreach (List<object> conditions in ConditionSets(rule))
            {
                Insert("rules", ("id", NewId()), ("conditions", JsonSerializer.Serialize(conditions)),
                    ("actions", actions));
            }
        }
    }

    /// <summary>
    /// The conditions of each rule one becomes. Actual's amounts have a sign, so one about an amount whichever way it
    /// went is one for money out and one for money in.
    /// </summary>
    /// <param name="rule">The rule.</param>
    private IEnumerable<List<object>> ConditionSets(AppRule rule)
    {
        if (rule.MatchMode == RuleMatchMode.Any)
        {
            return rule.Conditions.SelectMany(x => Sets([x]));
        }

        return Sets(rule.Conditions);
    }

    /// <summary>
    /// The sets of conditions that together take what all of <paramref name="conditions"/> do.
    /// </summary>
    /// <param name="conditions">The conditions.</param>
    private IEnumerable<List<object>> Sets(List<AppRuleCondition> conditions)
    {
        List<string> directions = conditions
            .Where(static x => x.Field == RuleField.Type)
            .Select(static x => x.Value.ToUpperInvariant())
            .Distinct()
            .ToList();

        bool hasAmount = conditions.Exists(static x => x.Field == RuleField.Amount);

        // Both ways at once takes nothing, as in FinTrack
        if (directions.Count > 1)
        {
            yield break;
        }

        List<object> rest = conditions
            .Where(static x => x.Field is RuleField.Description or RuleField.Account)
            .Select(ToActual)
            .ToList();

        if (directions.Count == 0 && !hasAmount)
        {
            yield return rest;
            yield break;
        }

        foreach (string option in new[] { "outflow", "inflow" })
        {
            string type = option == "outflow" ? nameof(TransactionType.Debit) : nameof(TransactionType.Credit);

            if (directions.Count > 0 && !string.Equals(directions[0], type, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            List<AmountRange> ranges = conditions
                .Where(static x => x.Field == RuleField.Amount)
                .Select(AmountRange.Of)
                .ToList();

            if (ranges.Count == 0)
            {
                ranges.Add(new AmountRange(0.01m, null));
            }

            yield return [.. rest, .. ranges.Select(x => ToActual(x, option))];
        }
    }

    /// <summary>
    /// A condition on the description or account.
    /// </summary>
    /// <param name="condition">The condition.</param>
    private object ToActual(AppRuleCondition condition)
    {
        if (condition.Field == RuleField.Account)
        {
            return new { op = "is", field = "acct", value = _accountIds[condition.Value] };
        }

        (string op, string value) = condition.Operator switch
        {
            RuleOperator.Equals => ("is", condition.Value),
            RuleOperator.Contains => ("contains", condition.Value),
            RuleOperator.StartsWith => ("matches", $"^{Escaped(condition.Value)}"),
            RuleOperator.EndsWith => ("matches", $"{Escaped(condition.Value)}$"),
            _ => ("matches", condition.Value)
        };

        return new { op, field = "imported_description", value };
    }

    /// <summary>
    /// A condition on the amount one way.
    /// </summary>
    /// <param name="range">The amounts.</param>
    /// <param name="direction">Which way, outflow or inflow.</param>
    private static object ToActual(AmountRange range, string direction)
    {
        Dictionary<string, bool> options = new() { [direction] = true };

        if (range.Low is { } low && range.High is { } high)
        {
            if (low == high)
            {
                return new { op = "is", field = "amount", value = Pence(low), options };
            }

            return new
            {
                op = "isbetween", field = "amount", value = new { num1 = Pence(low), num2 = Pence(high) }, options
            };
        }

        if (range.Low is { } from)
        {
            return new { op = "gte", field = "amount", value = Pence(from), options };
        }

        return new { op = "lte", field = "amount", value = Pence(range.High ?? 0), options };
    }

    /// <summary>
    /// An action, setting the category or the notes.
    /// </summary>
    /// <param name="action">The action.</param>
    private object ToActual(AppRuleAction action)
    {
        if (action.Type == RuleActionType.AddTag)
        {
            return new { op = "set", field = "category", value = _categoryIds[CategoryOf([action.Text!])!] };
        }

        return new { op = "set", field = "notes", value = action.Text };
    }

    /// <summary>
    /// A text to find as it is in a pattern. JavaScript doesn't need the space or <c>#</c> escaped as .NET does.
    /// </summary>
    /// <param name="text">The text.</param>
    private static string Escaped(string text) => Regex.Escape(text)
        .Replace("\\ ", " ", StringComparison.Ordinal)
        .Replace("\\#", "#", StringComparison.Ordinal);

    /// <summary>
    /// A transaction's parts with Actual's category for each, the whole of it when it isn't split.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    private List<AppPart> PartsOf(AppTransaction transaction)
    {
        if (transaction.Parts.Count == 0)
        {
            return [new AppPart(transaction.Amount, CategoryOf(transaction.Tags), transaction.Note)];
        }

        return transaction.Parts.ConvertAll(x => x with { Tag = x.Tag is null ? null : CategoryOf([x.Tag]) });
    }

    /// <summary>
    /// The one category for spending under some tags. A budget that covers several is a category itself, as Actual
    /// gives an amount to one, otherwise the first tag, one with a budget before one without.
    /// </summary>
    /// <param name="tags">The tags.</param>
    private string? CategoryOf(List<string> tags)
    {
        AppBudget? budget = _data.Budgets.Find(x => x.Tags.Exists(tags.Contains));

        if (budget is null)
        {
            return tags.FirstOrDefault();
        }

        if (budget.Tags.Count > 1)
        {
            return budget.Name;
        }

        return budget.Tags[0];
    }

    /// <summary>
    /// A category's id, null for none.
    /// </summary>
    /// <param name="category">Its name.</param>
    private string? CategoryId(string? category)
    {
        if (category is null)
        {
            return null;
        }

        return _categoryIds[category];
    }

    /// <summary>
    /// The payee with a name, written the first time it's needed.
    /// </summary>
    /// <param name="name">The name.</param>
    private string PayeeId(string name)
    {
        if (!_payeeIds.TryGetValue(name, out string? id))
        {
            id = WritePayee(name, null);
            _payeeIds.Add(name, id);
        }

        return id;
    }

    /// <summary>
    /// Writes a payee.
    /// </summary>
    /// <param name="name">Its name, empty for one that stands for an account.</param>
    /// <param name="accountId">The account it stands for in a transfer, null for the rest.</param>
    /// <returns>Its id.</returns>
    private string WritePayee(string name, string? accountId)
    {
        string id = NewId();
        Insert("payees", ("id", id), ("name", name), ("transfer_acct", accountId));
        Insert("payee_mapping", ("id", id), ("targetId", id));

        return id;
    }

    /// <summary>
    /// Adds a row to a table.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <param name="values">Its columns and what goes in each.</param>
    private void Insert(string table, params (string Column, object? Value)[] values)
    {
        string columns = string.Join(", ", values.Select(static x => x.Column));
        string parameters = string.Join(", ", values.Select(static x => $"${x.Column}"));

        Run($"INSERT INTO {table} ({columns}) VALUES ({parameters})", values);
    }

    /// <summary>
    /// Runs a statement.
    /// </summary>
    /// <param name="sql">The statement.</param>
    /// <param name="values">Its parameters' names and values.</param>
    private void Run(string sql, params (string Name, object? Value)[] values)
    {
        using SqliteCommand command = _database.CreateCommand();
#pragma warning disable CA2100 // Every table and column is named here, and what the user has goes in as parameters
        command.CommandText = sql;
#pragma warning restore CA2100

        foreach ((string name, object? value) in values)
        {
            command.Parameters.AddWithValue($"${name}", value ?? DBNull.Value);
        }

        command.ExecuteNonQuery();
    }

    /// <summary>
    /// An amount in whole pence, as Actual keeps it.
    /// </summary>
    /// <param name="amount">The amount.</param>
    private static long Pence(decimal amount) =>
        decimal.ToInt64(decimal.Round(amount * 100, MidpointRounding.AwayFromZero));

    /// <summary>
    /// A day as Actual keeps it, e.g. 20261203.
    /// </summary>
    /// <param name="day">The day.</param>
    private static int DayNumber(DateOnly day) => (day.Year * 10000) + (day.Month * 100) + day.Day;

    private static string NewId() => Guid.NewGuid().ToString();
}
