using System.Globalization;
using System.Text.Json;
using FinanceTracker.Contracts.OtherApps;
using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Domain.Common;
using Microsoft.Data.Sqlite;

namespace FinanceTracker.Infrastructure.OtherApps;

/// <summary>
/// Reads Actual Budget's own budget file, the <c>db.sqlite</c> in the zip its Export data makes. Only what's been in
/// it since 2021 is read, so older and newer versions of Actual both work. Amounts are whole pence and days are
/// numbers, e.g. 20261203.
/// </summary>
internal sealed class ActualReader
{
    /// <summary>
    /// How many months back a budget can last have been given money and still be brought over.
    /// </summary>
    private const int MonthsInUse = 12;

    private readonly SqliteConnection _database;
    private readonly string? _metadata;
    private readonly DateOnly _today;
    private readonly Dictionary<string, string> _accounts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _categories = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _payees = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _transferPayees = new(StringComparer.Ordinal);

    /// <param name="database">The budget file.</param>
    /// <param name="metadata">The zip's <c>metadata.json</c>, null when it has none.</param>
    /// <param name="today">Today, for which budgets are in use.</param>
    private ActualReader(SqliteConnection database, string? metadata, DateOnly today)
    {
        _database = database;
        _metadata = metadata;
        _today = today;
    }

    /// <summary>
    /// Reads the budget file.
    /// </summary>
    /// <param name="database">The content of <c>db.sqlite</c>.</param>
    /// <param name="metadata">The content of <c>metadata.json</c>, null when there's none.</param>
    /// <param name="today">Today.</param>
    /// <exception cref="DomainRuleException">It isn't one, or it's damaged.</exception>
    public static AppData Read(byte[] database, string? metadata, DateOnly today)
    {
        try
        {
            using SqliteConnection connection = MemoryDatabase.Open(database);

            return new ActualReader(connection, metadata, today).Read();
        }
        catch (Exception ex) when (ex is SqliteException or InvalidCastException or FormatException
                                       or OverflowException or ArgumentException)
        {
            throw new DomainRuleException("That Actual budget can't be read. Export it from Actual again.");
        }
    }

    /// <summary>
    /// Reads everything FinTrack has an equivalent for.
    /// </summary>
    private AppData Read()
    {
        EnsureTables("accounts", "categories", "category_groups", "category_mapping", "payees", "payee_mapping",
            "transactions", "rules");

        ReadCategories();
        ReadPayees();

        List<AppLeftOut> transactionsLeftOut = [];
        List<AppAccount> accounts = ReadAccounts(transactionsLeftOut);
        ActualRuleReader rules = new(_accounts, _categories, _payees, _transferPayees);

        rules.Read(ReadRules());

        return new AppData
        {
            App = OtherApp.Actual,
            Accounts = accounts,
            Budgets = ReadBudgets(),
            Rules = rules.Rules,
            RulesLeftOut = rules.LeftOut,
            TransactionsLeftOut = transactionsLeftOut
        };
    }

    /// <summary>
    /// Refuses a file without the tables it needs, or with something else by their names.
    /// </summary>
    /// <param name="names">The tables.</param>
    private void EnsureTables(params string[] names)
    {
        if (names.Any(x => !HasTable(x)))
        {
            throw new DomainRuleException("That isn't an Actual budget, or it's from a version too old to read.");
        }
    }

    /// <summary>
    /// Whether the file has a table by a name.
    /// </summary>
    /// <param name="name">The name.</param>
    private bool HasTable(string name)
    {
        using SqliteCommand command = _database.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = $name";
        command.Parameters.AddWithValue("$name", name);

        return Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture) == 1;
    }

    /// <summary>
    /// The categories' names by id, a merged one's id giving what it was merged into. Income's own aren't tags, and
    /// two with the same name in different groups are told apart by them.
    /// </summary>
    private void ReadCategories()
    {
        List<string?[]> categories = Rows("""
            SELECT c.id, c.name, g.name FROM categories c
            LEFT JOIN category_groups g ON g.id = c.cat_group
            WHERE c.tombstone = 0
            """);

        ILookup<string, string?[]> byName = categories.ToLookup(static x => x[1]?.Trim() ?? "",
            StringComparer.OrdinalIgnoreCase);

        foreach (IGrouping<string, string?[]> named in byName.Where(static x => x.Key.Length > 0))
        {
            foreach (string?[] category in named)
            {
                _categories[category[0]!] = CategoryName.For(named.Key, category[2], named.Count() > 1);
            }
        }

        foreach (string?[] mapping in Rows("SELECT id, transferId FROM category_mapping"))
        {
            if (mapping[0] is { } from && mapping[1] is { } to && _categories.TryGetValue(to, out string? name))
            {
                _categories.TryAdd(from, name);
            }
        }
    }

    /// <summary>
    /// The payees' names by id, and the account each transfer payee stands for.
    /// </summary>
    private void ReadPayees()
    {
        Dictionary<string, string> accountNames = Rows("SELECT id, name FROM accounts")
            .ToDictionary(static x => x[0]!, static x => x[1] ?? "", StringComparer.Ordinal);

        foreach (string?[] payee in Rows("SELECT id, name, transfer_acct FROM payees"))
        {
            if (payee[2] is { } account && accountNames.TryGetValue(account, out string? accountName))
            {
                _transferPayees[payee[0]!] = accountName;
            }
            else if (!string.IsNullOrWhiteSpace(payee[1]))
            {
                _payees[payee[0]!] = payee[1]!.Trim();
            }
        }

        foreach (string?[] mapping in Rows("SELECT id, targetId FROM payee_mapping WHERE id <> targetId"))
        {
            if (mapping[0] is { } from && mapping[1] is { } to && _payees.TryGetValue(to, out string? name))
            {
                _payees[from] = name;
            }
        }
    }

    /// <summary>
    /// The accounts with their transactions, the split ones' parts with them.
    /// </summary>
    /// <param name="leftOut">What's left out, added to.</param>
    private List<AppAccount> ReadAccounts(List<AppLeftOut> leftOut)
    {
        List<AppAccount> accounts = [];
        Dictionary<string, AppAccount> byId = new(StringComparer.Ordinal);

        foreach (string?[] row in Rows("SELECT id, name FROM accounts WHERE tombstone = 0 ORDER BY closed, name"))
        {
            AppAccount account = new(string.IsNullOrWhiteSpace(row[1]) ? "Unnamed" : row[1]!.Trim());
            accounts.Add(account);
            byId[row[0]!] = account;
            _accounts[row[0]!] = account.Name;
        }

        ILookup<string, AppPart> parts = Rows("""
                SELECT COALESCE(parent_id, SUBSTR(id, 1, INSTR(id, '/') - 1)), amount, category, notes
                FROM transactions WHERE isChild = 1 AND tombstone = 0 ORDER BY sort_order DESC
                """)
            .ToLookup(static x => x[0] ?? "", x => new AppPart(Money(x[1]), Category(x[2]), Blank(x[3])));

        int balances = 0;

        foreach (string?[] row in Rows("""

                     SELECT id, acct, amount, date, description, imported_description, category, notes,
                            starting_balance_flag
                     FROM transactions
                     WHERE isChild = 0 AND tombstone = 0 AND date IS NOT NULL
                     ORDER BY date, sort_order
                     """))
        {
            if (row[1] is not { } accountId || !byId.TryGetValue(accountId, out AppAccount? account))
            {
                continue;
            }

            string? payee = row[4] is { } payeeId ? _payees.GetValueOrDefault(payeeId) : null;

            if (row[8] == "1" || AppBalances.IsOne(payee))
            {
                balances++;
                continue;
            }

            account.Transactions.Add(ToTransaction(row, payee, parts[row[0]!].ToList()));
        }

        AppBalances.LeaveOut(leftOut, balances);

        return accounts;
    }

    /// <summary>
    /// One transaction. Tags in its notes come too, as Actual has them besides its one category.
    /// </summary>
    /// <param name="row">Its row.</param>
    /// <param name="payee">Who it was with, null when that isn't known.</param>
    /// <param name="parts">Its parts, none when it isn't split.</param>
    private AppTransaction ToTransaction(string?[] row, string? payee, List<AppPart> parts)
    {
        decimal amount = Money(row[2]);
        string? transferAccount = row[4] is { } payeeId ? _transferPayees.GetValueOrDefault(payeeId) : null;
        string description = Blank(row[5]) ?? payee ?? AppTransfers.Describe(transferAccount, amount) ?? "Unnamed";
        List<string> tags = [];

        if (parts.Count == 0 && Category(row[6]) is { } category)
        {
            tags.Add(category);
        }

        if (parts.Count == 0)
        {
            tags.AddRange(AppTags.In(row[7]));
        }

        return new AppTransaction(DateOnly.ParseExact(row[3]!, "yyyyMMdd", CultureInfo.InvariantCulture), description,
            amount)
        {
            Payee = payee,
            Tags = tags,
            Note = AppTags.WithoutTrailing(row[7]),
            Parts = parts,
            TransferAccount = transferAccount
        };
    }

    /// <summary>
    /// Each rule's stage, conditions, whether it needs all of them, and actions, in the order they run. Every rule
    /// needed all of its conditions until 2023, when a column came to say.
    /// </summary>
    private List<string?[]> ReadRules()
    {
        string matchMode = "'and'";

        if (Rows("SELECT name FROM pragma_table_info('rules')").Exists(static x => x[0] == "conditions_op"))
        {
            matchMode = "conditions_op";
        }

        return Rows($"""
            SELECT stage, conditions, {matchMode}, actions FROM rules
            WHERE tombstone = 0
            ORDER BY CASE stage WHEN 'pre' THEN 0 WHEN 'post' THEN 2 ELSE 1 END, rowid
            """);
    }

    /// <summary>
    /// The categories given money each month lately, as budgets. Actual keeps an envelope budget and a tracking one
    /// apart, and only the one in use is read. An envelope always keeps what's left.
    /// </summary>
    private List<AppBudget> ReadBudgets()
    {
        bool isTracking = BudgetType() is "tracking" or "report";
        string table = isTracking ? "reflect_budgets" : "zero_budgets";

        if (!HasTable(table))
        {
            return [];
        }

        DateOnly oldest = _today.AddMonths(-MonthsInUse);

        List<string?[]> rows = Rows($"""
            SELECT b.category, b.month, b.amount, b.carryover FROM {table} b
            JOIN categories c ON c.id = b.category
            WHERE b.amount > 0 AND c.tombstone = 0 AND c.is_income = 0
              AND b.month BETWEEN {MonthNumber(oldest)} AND {MonthNumber(_today)}
            ORDER BY c.name, b.month
            """);

        List<AppBudget> budgets = [];

        foreach (IGrouping<string?, string?[]> category in rows.GroupBy(static x => x[0]))
        {
            if (Category(category.Key) is not { } name)
            {
                continue;
            }

            string?[] latest = category.Last();

            budgets.Add(new AppBudget(name, [name],
                [new BudgetLimit(new DateOnly(_today.Year, _today.Month, 1), Money(latest[2]))],
                Rollover(isTracking, carriesOver: latest[3] == "1")));
        }

        return budgets;
    }

    /// <summary>
    /// What a category carries into the next month.
    /// </summary>
    /// <param name="isTracking">Whether it's a tracking budget.</param>
    /// <param name="carriesOver">Whether the category is set to roll over, overspending included.</param>
    private static RolloverMode Rollover(bool isTracking, bool carriesOver)
    {
        if (carriesOver)
        {
            return RolloverMode.CarryBoth;
        }

        if (isTracking)
        {
            return RolloverMode.None;
        }

        return RolloverMode.CarryUnderspend;
    }

    /// <summary>
    /// Which kind of budget is in use, from the file, or the zip's metadata as older versions kept it.
    /// </summary>
    private string? BudgetType()
    {
        if (HasTable("preferences"))
        {
            string? kept = Rows("SELECT value FROM preferences WHERE id = 'budgetType'").FirstOrDefault()?[0];

            if (kept is not null)
            {
                return kept;
            }
        }

        if (_metadata is null)
        {
            return null;
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(_metadata);

            if (document.RootElement.ValueKind == JsonValueKind.Object &&

                document.RootElement.TryGetProperty("budgetType", out JsonElement type) &&
                type.ValueKind == JsonValueKind.String)
            {
                return type.GetString();
            }
        }
        catch (JsonException)
        {
            // Only says which kind of budget, so the usual one is read
        }

        return null;
    }

    /// <summary>
    /// A category's name, null when there's none or it's been deleted.
    /// </summary>
    /// <param name="id">Its id.</param>
    private string? Category(string? id)
    {
        if (id is null)
        {
            return null;
        }

        return _categories.GetValueOrDefault(id);
    }

    /// <summary>
    /// Every row a query gives, each value as text.
    /// </summary>
    /// <param name="sql">The query.</param>
    private List<string?[]> Rows(string sql)
    {
        using SqliteCommand command = _database.CreateCommand();
#pragma warning disable CA2100 // Every query is written here, nothing from the file or the user is in one
        command.CommandText = sql;
#pragma warning restore CA2100
        using SqliteDataReader reader = command.ExecuteReader();
        List<string?[]> rows = [];

        while (reader.Read())
        {
            string?[] row = new string?[reader.FieldCount];

            for (int column = 0; column < row.Length; column++)
            {
                if (!reader.IsDBNull(column))
                {
                    row[column] = Convert.ToString(reader.GetValue(column), CultureInfo.InvariantCulture);
                }
            }

            rows.Add(row);
        }

        return rows;
    }

    /// <summary>
    /// Whole pence as an amount.
    /// </summary>
    /// <param name="pence">The pence, null for none.</param>
    private static decimal Money(string? pence) =>
        decimal.Parse(pence ?? "0", NumberStyles.Float, CultureInfo.InvariantCulture) / 100;

    /// <summary>
    /// Text without the space around it, null when that leaves nothing.
    /// </summary>
    /// <param name="text">The text.</param>
    private static string? Blank(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        return text.Trim();
    }

    /// <summary>
    /// A month as Actual writes it, e.g. 202612.
    /// </summary>
    /// <param name="day">A day in it.</param>
    private static int MonthNumber(DateOnly day) => (day.Year * 100) + day.Month;
}
