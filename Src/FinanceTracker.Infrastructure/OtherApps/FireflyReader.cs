using System.Globalization;
using FinanceTracker.Contracts.OtherApps;
using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Infrastructure.Imports;

namespace FinanceTracker.Infrastructure.OtherApps;

/// <summary>
/// Reads Firefly III's CSV exports, the transactions and, when they're there, the budgets and rules. A transaction
/// goes from one account to another, only some of which are the user's own.
/// </summary>
internal sealed class FireflyReader
{
    /// <summary>
    /// The longest a budget's period can be and still be a month.
    /// </summary>
    private const int LongestMonth = 31;

    /// <summary>
    /// The shortest a budget's period can be and still be a month.
    /// </summary>
    private const int ShortestMonth = 28;

    /// <summary>
    /// The kinds of account that are the user's own, rather than a shop or an employer.
    /// </summary>
    private static readonly HashSet<string> OwnTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Asset account", "Default account", "Loan", "Debt", "Mortgage"
    };

    /// <summary>
    /// The kinds of transaction that only set a balance.
    /// </summary>
    private static readonly HashSet<string> BalanceTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Opening balance", "Reconciliation", "Liability credit"
    };

    /// <summary>
    /// The start of the tag its importer puts on everything it brings in, which says nothing about the spending.
    /// </summary>
    private const string ImportTag = "Data Import on ";

    private readonly List<CsvTable> _tables;
    private readonly DateOnly _today;
    private readonly Dictionary<string, AppAccount> _accounts = new(StringComparer.Ordinal);
    private readonly List<AppLeftOut> _transactionsLeftOut = [];
    private readonly List<AppLeftOut> _budgetsLeftOut = [];

    /// <param name="tables">The export's files.</param>
    /// <param name="today">Today.</param>
    private FireflyReader(List<CsvTable> tables, DateOnly today)
    {
        _tables = tables;
        _today = today;
    }

    /// <summary>
    /// Whether a file is one of Firefly III's.
    /// </summary>
    /// <param name="table">The file.</param>
    public static bool Knows(CsvTable table) => IsTransactions(table) || IsBudgets(table) || IsRules(table);

    /// <summary>
    /// Reads the export.
    /// </summary>
    /// <param name="tables">Its files, any of them.</param>
    /// <param name="today">Today.</param>
    public static AppData Read(List<CsvTable> tables, DateOnly today) => new FireflyReader(tables, today).Read();

    /// <summary>
    /// Whether a file is the transactions.
    /// </summary>
    /// <param name="table">The file.</param>
    private static bool IsTransactions(CsvTable table) =>
        table.Has("journal_id", "type", "amount", "date", "source_name", "destination_name");

    /// <summary>
    /// Whether a file is the budgets.
    /// </summary>
    /// <param name="table">The file.</param>
    private static bool IsBudgets(CsvTable table) =>
        table.Has("budget_id", "name", "start_date", "end_date", "amount");

    /// <summary>
    /// Whether a file is the rules.
    /// </summary>
    /// <param name="table">The file.</param>
    private static bool IsRules(CsvTable table) => table.Has("rule_id", "row_contains", "trigger_type", "action_type");

    /// <summary>
    /// Reads each kind of file there is.
    /// </summary>
    private AppData Read()
    {
        foreach (CsvTable table in _tables.Where(IsTransactions))
        {
            ReadTransactions(table);
        }

        List<AppAccount> accounts = _accounts.Values
            .Select(static x => x with { Transactions = x.Transactions.OrderBy(static y => y.Date).ToList() })
            .OrderBy(static x => x.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        FireflyRuleReader rules = new(_accounts.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase));

        foreach (CsvTable table in _tables.Where(IsRules))
        {
            rules.Read(table);
        }

        return new AppData
        {
            App = OtherApp.Firefly,
            Accounts = accounts,
            Budgets = _tables.Where(IsBudgets).SelectMany(ReadBudgets).ToList(),
            BudgetsLeftOut = _budgetsLeftOut,
            Rules = rules.Rules,
            RulesLeftOut = rules.LeftOut,
            TransactionsLeftOut = _transactionsLeftOut
        };
    }

    /// <summary>
    /// Reads the transactions onto the user's own accounts. The parts of a split one are lines of the same group.
    /// </summary>
    /// <param name="table">The file.</param>
    private void ReadTransactions(CsvTable table)
    {
        int balances = 0;
        List<FireflyLine> lines = [];

        foreach (CsvLine line in table.Lines)
        {
            if (BalanceTypes.Contains(table.Get(line, "type")))
            {
                balances++;
                continue;
            }

            if (!DateTimeOffset.TryParse(table.Get(line, "date"), CultureInfo.InvariantCulture, DateTimeStyles.None,
                    out DateTimeOffset date))
            {
                LeaveOut(line, "Its day can't be read");
                continue;
            }

            if (!TryAmount(table.Get(line, "amount"), out decimal amount))
            {
                LeaveOut(line, "Its amount can't be read");
                continue;
            }

            lines.Add(new FireflyLine(line, DateOnly.FromDateTime(date.DateTime), Math.Abs(amount)));
        }

        foreach (IGrouping<string, FireflyLine> group in lines.GroupBy(x => GroupOf(table, x)))
        {
            AddTo(table, "source", group.ToList());
            AddTo(table, "destination", group.ToList());
        }

        AppBalances.LeaveOut(_transactionsLeftOut, balances);
    }

    /// <summary>
    /// The group a line is in, on its own when the file doesn't say.
    /// </summary>
    /// <param name="table">The file.</param>
    /// <param name="line">The line.</param>
    private static string GroupOf(CsvTable table, FireflyLine line) =>
        table.GetOrNull(line.Line, "group_id") ?? $"line {line.Line.Row.ToString(CultureInfo.InvariantCulture)}";

    /// <summary>
    /// Adds a group to the user's own accounts on one side of it, money out of the source and into the destination.
    /// </summary>
    /// <param name="table">The file.</param>
    /// <param name="side">Which side, source or destination.</param>
    /// <param name="lines">The group's lines.</param>
    private void AddTo(CsvTable table, string side, List<FireflyLine> lines)
    {
        IEnumerable<IGrouping<string, FireflyLine>> byAccount = lines
            .Where(x => OwnTypes.Contains(table.Get(x.Line, $"{side}_type")))
            .GroupBy(x => table.Get(x.Line, $"{side}_name"));

        foreach (IGrouping<string, FireflyLine> onAccount in byAccount)
        {
            if (!_accounts.TryGetValue(onAccount.Key, out AppAccount? account))
            {
                account = new AppAccount(onAccount.Key);
                _accounts.Add(onAccount.Key, account);
            }

            account.Transactions.Add(ToTransaction(table, side == "source", onAccount.ToList()));
        }
    }

    /// <summary>
    /// One transaction from its line, or from each of its parts'.
    /// </summary>
    /// <param name="table">The file.</param>
    /// <param name="isMoneyOut">Whether it's on the account the money left.</param>
    /// <param name="lines">Its lines.</param>
    private static AppTransaction ToTransaction(CsvTable table, bool isMoneyOut, List<FireflyLine> lines)
    {
        CsvLine first = lines[0].Line;
        string otherSide = isMoneyOut ? "destination" : "source";
        string otherAccount = table.Get(first, $"{otherSide}_name");
        string? transferAccount = null;

        if (OwnTypes.Contains(table.Get(first, $"{otherSide}_type")))
        {
            transferAccount = otherAccount;
        }

        List<(decimal Amount, string? Currency)> amounts =
            lines.ConvertAll(x => AmountOn(table, x, isMoneyOut, transferAccount is not null));

        string description = table.GetOrNull(first, "description") ?? otherAccount;

        if (lines.Count == 1)
        {
            return new AppTransaction(lines[0].Day, description, amounts[0].Amount)
            {
                Payee = otherAccount,
                Currency = amounts[0].Currency,
                Tags = TagsOf(table, first),
                Note = table.GetOrNull(first, "notes"),
                TransferAccount = transferAccount
            };
        }

        List<AppPart> parts = lines
            .Select((x, index) => new AppPart(amounts[index].Amount, TagsOf(table, x.Line).FirstOrDefault(),
                table.GetOrNull(x.Line, "description")))
            .ToList();

        return new AppTransaction(lines[0].Day, table.GetOrNull(first, "group_title") ?? description,
            amounts.Sum(static x => x.Amount))
        {
            Payee = otherAccount,
            Currency = amounts[0].Currency,
            Parts = parts,
            TransferAccount = transferAccount
        };
    }

    /// <summary>
    /// A line's amount and currency on one side of it. A transfer between two currencies says what arrived in the
    /// other one.
    /// </summary>
    /// <param name="table">The file.</param>
    /// <param name="line">The line.</param>
    /// <param name="isMoneyOut">Whether it's on the account the money left.</param>
    /// <param name="isTransfer">Whether both accounts are the user's own.</param>
    private static (decimal Amount, string? Currency) AmountOn(CsvTable table, FireflyLine line, bool isMoneyOut,
        bool isTransfer)
    {
        string? currency = table.GetOrNull(line.Line, "currency_code");

        if (isMoneyOut)
        {
            return (-line.Amount, currency);
        }

        if (isTransfer && table.GetOrNull(line.Line, "foreign_currency_code") is { } foreignCurrency &&
            TryAmount(table.Get(line.Line, "foreign_amount"), out decimal foreign))
        {
            return (Math.Abs(foreign), foreignCurrency);
        }

        return (line.Amount, currency);
    }

    /// <summary>
    /// A line's category, budget and tags, each a tag here. The budget's is what a FinTrack budget covers.
    /// </summary>
    /// <param name="table">The file.</param>
    /// <param name="line">The line.</param>
    private static List<string> TagsOf(CsvTable table, CsvLine line)
    {
        List<string> tags = table.Get(line, "tags")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(static x => !x.StartsWith(ImportTag, StringComparison.Ordinal))
            .ToList();

        return new[] { table.GetOrNull(line, "category"), table.GetOrNull(line, "budget") }
            .OfType<string>()
            .Concat(tags)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// The budgets, each at its latest monthly amount. A line is one period of one budget.
    /// </summary>
    /// <param name="table">The file.</param>
    private List<AppBudget> ReadBudgets(CsvTable table)
    {
        List<AppBudget> budgets = [];

        foreach (IGrouping<string, CsvLine> lines in table.Lines.GroupBy(x => table.Get(x, "name")))
        {
            if (lines.Key.Length == 0 || !IsYes(table.Get(lines.First(), "active")))
            {
                continue;
            }

            List<(DateOnly Start, DateOnly End, decimal Amount)> periods = lines
                .Select(x => Period(table, x))
                .OfType<(DateOnly Start, DateOnly End, decimal Amount)>()
                .Where(x => x.Start <= _today)
                .OrderBy(static x => x.Start)
                .ToList();

            if (periods.Count == 0)
            {
                _budgetsLeftOut.Add(new AppLeftOut { Name = lines.Key, Reason = "It has no amount set" });
                continue;
            }

            (DateOnly start, DateOnly end, decimal amount) = periods[^1];
            int days = end.DayNumber - start.DayNumber + 1;

            if (days is < ShortestMonth or > LongestMonth)
            {
                _budgetsLeftOut.Add(new AppLeftOut { Name = lines.Key, Reason = "It isn't a monthly budget" });
                continue;
            }

            budgets.Add(new AppBudget(lines.Key, [lines.Key],
                [new BudgetLimit(new DateOnly(_today.Year, _today.Month, 1), amount)], RolloverMode.None));
        }

        return budgets;
    }

    /// <summary>
    /// One period of a budget, null when it has no amount.
    /// </summary>
    /// <param name="table">The file.</param>
    /// <param name="line">The line.</param>
    private static (DateOnly Start, DateOnly End, decimal Amount)? Period(CsvTable table, CsvLine line)
    {
        const string format = "yyyy-MM-dd";
        string start = table.Get(line, "start_date");
        string end = table.Get(line, "end_date");

        if (ImportDates.TryParse(start, format, out DateOnly from) && ImportDates.TryParse(end, format, out DateOnly to) &&
            TryAmount(table.Get(line, "amount"), out decimal amount))
        {
            return (from, to, amount);
        }

        return null;
    }

    /// <summary>
    /// Whether a yes or no column says yes, a 1 in Firefly's files.
    /// </summary>
    /// <param name="value">What it says.</param>
    public static bool IsYes(string value) =>
        value == "1" || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Reads an amount, always with a dot and often with more places than money has, e.g. -12.500000000000.
    /// </summary>
    /// <param name="value">The amount as written.</param>
    /// <param name="amount">The amount.</param>
    private static bool TryAmount(string value, out decimal amount) =>
        decimal.TryParse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out amount);

    /// <summary>
    /// Leaves out a line that can't be read.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="reason">Why.</param>
    private void LeaveOut(CsvLine line, string reason) => _transactionsLeftOut.Add(new AppLeftOut
    {
        Name = $"Row {line.Row.ToString(CultureInfo.InvariantCulture)}", Reason = reason
    });
}
