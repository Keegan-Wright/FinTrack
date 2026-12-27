using System.Globalization;
using System.Text.RegularExpressions;
using FinanceTracker.Contracts.OtherApps;
using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Infrastructure.Imports;

namespace FinanceTracker.Infrastructure.OtherApps;

/// <summary>
/// Reads YNAB's plan export, a register of every account's transactions and the plan with what each category was
/// given each month. Days and amounts are written the way the plan is set to show them. It has no rules.
/// </summary>
internal sealed partial class YnabReader
{
    /// <summary>
    /// How many months back a category can last have been given money and still be brought over as a budget.
    /// </summary>
    private const int MonthsInUse = 12;

    private const string TransferPrefix = "Transfer : ";

    /// <summary>
    /// The groups YNAB keeps for itself, which aren't categories of spending.
    /// </summary>
    private static readonly HashSet<string> OwnGroups = new(StringComparer.OrdinalIgnoreCase)
    {
        "Inflow", "Credit Card Payments", "Internal Master Category"
    };

    private static readonly string[] MonthFormats = ["MMM yyyy", "MMMM yyyy", "yyyy-MM", "yyyy-MM-dd", "MM/yyyy"];

    private readonly List<CsvTable> _registers;
    private readonly List<CsvTable> _plans;
    private readonly DateOnly _today;
    private readonly HashSet<string> _sharedNames;

    /// <param name="tables">The export's files.</param>
    /// <param name="today">Today.</param>
    private YnabReader(List<CsvTable> tables, DateOnly today)
    {
        _registers = tables.Where(IsRegister).ToList();
        _plans = tables.Where(IsPlan).ToList();
        _today = today;
        _sharedNames = SharedNames();
    }

    /// <summary>
    /// Whether a file is one of YNAB's.
    /// </summary>
    /// <param name="table">The file.</param>
    public static bool Knows(CsvTable table) => IsRegister(table) || IsPlan(table);

    /// <summary>
    /// Reads the export.
    /// </summary>
    /// <param name="tables">Its files, either or both.</param>
    /// <param name="dateFormat">How its days are written, null to work it out.</param>
    /// <param name="today">Today.</param>
    public static AppData Read(List<CsvTable> tables, string? dateFormat, DateOnly today) =>
        new YnabReader(tables, today).Read(dateFormat);

    /// <summary>
    /// Whether a file is the register.
    /// </summary>
    /// <param name="table">The file.</param>
    private static bool IsRegister(CsvTable table) => table.Has("Account", "Date", "Payee", "Outflow", "Inflow");

    /// <summary>
    /// Whether a file is the plan, whose amounts were called Budgeted before they were Assigned.
    /// </summary>
    /// <param name="table">The file.</param>
    private static bool IsPlan(CsvTable table) =>
        table.Has("Month", "Category", "Activity") && (table.Has("Assigned") || table.Has("Budgeted"));

    /// <summary>
    /// Reads the register and the plan.
    /// </summary>
    /// <param name="dateFormat">How its days are written, null to work it out.</param>
    private AppData Read(string? dateFormat)
    {
        List<string> formats = ImportDates.FormatsReading(
            _registers.SelectMany(static x => x.Lines.Select(line => x.Get(line, "Date"))).ToList());

        string? format = formats.FirstOrDefault();

        if (dateFormat is not null && formats.Contains(dateFormat))
        {
            format = dateFormat;
        }

        List<AppLeftOut> leftOut = [];

        return new AppData
        {
            App = OtherApp.Ynab,
            Accounts = ReadAccounts(format, leftOut),
            Budgets = ReadBudgets(),
            TransactionsLeftOut = leftOut,
            DateFormat = format,
            DateFormats = formats
        };
    }

    /// <summary>
    /// The accounts in the register with their transactions, oldest first.
    /// </summary>
    /// <param name="format">How its days are written, null when nothing reads them.</param>
    /// <param name="leftOut">What's left out, added to.</param>
    private List<AppAccount> ReadAccounts(string? format, List<AppLeftOut> leftOut)
    {
        Dictionary<string, AppAccount> accounts = new(StringComparer.Ordinal);
        int balances = 0;

        foreach (CsvTable register in _registers)
        {
            foreach (List<CsvLine> lines in Together(register))
            {
                string payee = register.Get(lines[0], "Payee");

                if (AppBalances.IsOne(payee))
                {
                    balances++;
                    continue;
                }

                if (format is null || !ImportDates.TryParse(register.Get(lines[0], "Date"), format, out DateOnly day))
                {
                    leftOut.Add(CantRead(lines[0], "Its day can't be read"));
                    continue;
                }

                List<decimal?> amounts = lines.Select(x => Amount(register, x)).ToList();

                if (amounts.Contains(null))
                {
                    leftOut.Add(CantRead(lines[0], "Its amount can't be read"));
                    continue;
                }

                string name = register.Get(lines[0], "Account");

                if (!accounts.TryGetValue(name, out AppAccount? account))
                {
                    account = new AppAccount(name);
                    accounts.Add(name, account);
                }

                account.Transactions.Add(ToTransaction(register, lines, day, payee,
                    amounts.ConvertAll(static x => x!.Value)));
            }
        }

        AppBalances.LeaveOut(leftOut, balances);

        // The register is newest first
        return accounts.Values
            .Select(static x => x with { Transactions = x.Transactions.OrderBy(static y => y.Date).ToList() })
            .OrderBy(static x => x.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// The register's lines, those of one split transaction together. YNAB numbers them in the memo, e.g.
    /// <c>Split (1/3) for the house</c>.
    /// </summary>
    /// <param name="register">The register.</param>
    private static List<List<CsvLine>> Together(CsvTable register)
    {
        List<List<CsvLine>> transactions = [];
        int left = 0;

        foreach (CsvLine line in register.Lines)
        {
            Match split = SplitPattern().Match(register.Get(line, "Memo"));
            bool isPart = split.Success;

            if (isPart && left > 0 && IsSamePayment(register, transactions[^1][0], line))
            {
                transactions[^1].Add(line);
                left--;
                continue;
            }

            transactions.Add([line]);
            left = 0;

            if (isPart && int.TryParse(split.Groups[2].Value, CultureInfo.InvariantCulture, out int count))
            {
                left = count - 1;
            }
        }

        return transactions;
    }

    /// <summary>
    /// Whether two lines are of the same payment, on the same account and day.
    /// </summary>
    /// <param name="register">The register.</param>
    /// <param name="first">One line.</param>
    /// <param name="second">The other.</param>
    private static bool IsSamePayment(CsvTable register, CsvLine first, CsvLine second) =>
        register.Get(first, "Account") == register.Get(second, "Account") &&
        register.Get(first, "Date") == register.Get(second, "Date");

    /// <summary>
    /// One transaction from its line, or from each of its parts'.
    /// </summary>
    /// <param name="register">The register.</param>
    /// <param name="lines">Its lines.</param>
    /// <param name="day">The day it happened.</param>
    /// <param name="payee">Who it was with, empty for none.</param>
    /// <param name="amounts">Each line's amount.</param>
    private AppTransaction ToTransaction(CsvTable register, List<CsvLine> lines, DateOnly day, string payee,
        List<decimal> amounts)
    {
        decimal amount = amounts.Sum();
        string? transferAccount = null;

        if (payee.StartsWith(TransferPrefix, StringComparison.Ordinal))
        {
            transferAccount = payee[TransferPrefix.Length..].Trim();
        }

        string? memo = Memo(register, lines[0]);
        string description = AppTransfers.Describe(transferAccount, amount) ?? payee;

        if (description.Length == 0)
        {
            description = memo ?? "Unnamed";
        }

        if (lines.Count == 1)
        {
            List<string> tags = AppTags.In(memo);

            if (Category(register, lines[0]) is { } category)
            {
                tags.Insert(0, category);
            }

            return new AppTransaction(day, description, amount)
            {
                Tags = tags, Note = AppTags.WithoutTrailing(memo), TransferAccount = transferAccount
            };
        }

        List<AppPart> parts = lines
            .Select((line, index) =>
                new AppPart(amounts[index], Category(register, line), Memo(register, line)))
            .ToList();

        return new AppTransaction(day, description, amount) { Parts = parts, TransferAccount = transferAccount };
    }

    /// <summary>
    /// A line's amount, money in less money out, null when it can't be read.
    /// </summary>
    /// <param name="register">The register.</param>
    /// <param name="line">The line.</param>
    private static decimal? Amount(CsvTable register, CsvLine line)
    {
        string moneyIn = register.Get(line, "Inflow");
        string moneyOut = register.Get(line, "Outflow");
        decimal paidIn = 0;
        decimal paidOut = 0;

        if (moneyIn.Length > 0 && !ImportAmounts.TryParse(moneyIn, out paidIn))
        {
            return null;
        }

        if (moneyOut.Length > 0 && !ImportAmounts.TryParse(moneyOut, out paidOut))
        {
            return null;
        }

        return paidIn - paidOut;
    }

    /// <summary>
    /// A line's memo without the part of a split it says it is, null when that's all it was.
    /// </summary>
    /// <param name="register">The register.</param>
    /// <param name="line">The line.</param>
    private static string? Memo(CsvTable register, CsvLine line)
    {
        string memo = SplitPattern().Replace(register.Get(line, "Memo"), "").Trim();

        if (memo.Length == 0)
        {
            return null;
        }

        return memo;
    }

    /// <summary>
    /// A line's category as a tag, null for none or one of YNAB's own, e.g. money ready to assign.
    /// </summary>
    /// <param name="table">The file.</param>
    /// <param name="line">The line.</param>
    private string? Category(CsvTable table, CsvLine line)
    {
        string group = table.Get(line, "Category Group");
        string? name = table.GetOrNull(line, "Category");

        if (name is null || OwnGroups.Contains(group))
        {
            return null;
        }

        return CategoryName.For(name, group, _sharedNames.Contains(name));
    }

    /// <summary>
    /// The categories' names that more than one group has.
    /// </summary>
    private HashSet<string> SharedNames() =>
        _registers.Concat(_plans)
            .SelectMany(static x => x.Lines.Select(line =>
                (Group: x.Get(line, "Category Group"), Name: x.Get(line, "Category"))))
            .Where(static x => x.Name.Length > 0 && !OwnGroups.Contains(x.Group))
            .Distinct()
            .GroupBy(static x => x.Name, StringComparer.OrdinalIgnoreCase)
            .Where(static x => x.Count() > 1)
            .Select(static x => x.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The categories given money lately, as budgets at what they were last given. YNAB always keeps what's left.
    /// </summary>
    private List<AppBudget> ReadBudgets()
    {
        DateOnly thisMonth = new(_today.Year, _today.Month, 1);
        Dictionary<string, (DateOnly Month, decimal Amount)> latest = new(StringComparer.Ordinal);

        foreach (CsvTable plan in _plans)
        {
            string assignedColumn = plan.Has("Assigned") ? "Assigned" : "Budgeted";

            foreach (CsvLine line in plan.Lines)
            {
                if (Category(plan, line) is not { } name ||

                    !DateOnly.TryParseExact(plan.Get(line, "Month"), MonthFormats, CultureInfo.InvariantCulture,
                        DateTimeStyles.None, out DateOnly month) ||
                    !ImportAmounts.TryParse(plan.Get(line, assignedColumn), out decimal assigned))
                {
                    continue;
                }

                bool isInUse = assigned > 0 && month <= thisMonth && month >= thisMonth.AddMonths(-MonthsInUse);

                // The month is the default, before any other, when there's nothing kept yet
                if (isInUse && month > latest.GetValueOrDefault(name).Month)
                {
                    latest[name] = (month, assigned);
                }
            }
        }

        return latest
            .OrderBy(static x => x.Key, StringComparer.CurrentCultureIgnoreCase)
            .Select(x => new AppBudget(x.Key, [x.Key], [new BudgetLimit(thisMonth, x.Value.Amount)],
                RolloverMode.CarryUnderspend))
            .ToList();
    }

    /// <summary>
    /// A line that can't be read.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="reason">Why.</param>
    private static AppLeftOut CantRead(CsvLine line, string reason) => new()
    {
        Name = $"Row {line.Row.ToString(CultureInfo.InvariantCulture)}", Reason = reason
    };

    [GeneratedRegex(@"^\s*Split \((\d+)/(\d+)\)")]
    private static partial Regex SplitPattern();
}
