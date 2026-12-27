using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Rules;

namespace FinanceTracker.Infrastructure.OtherApps;

/// <summary>
/// Writes a CSV for each account in the columns YNAB's file import takes. It takes no categories, splits, budgets or
/// rules, so tags go in the memo, and the budgets and rules are lists to set up by hand.
/// </summary>
internal static class YnabWriter
{
    private static readonly string[] Header = ["Date", "Payee", "Memo", "Outflow", "Inflow"];

    /// <summary>
    /// The zip of files.
    /// </summary>
    /// <param name="data">What goes in it.</param>
    public static byte[] Write(AppData data)
    {
        ArgumentNullException.ThrowIfNull(data);

        return AppCsv.Zip(zip =>
        {
            HashSet<string> taken = new(StringComparer.OrdinalIgnoreCase);

            foreach (AppAccount account in data.Accounts)
            {
                AppCsv.Add(zip, $"accounts/{FileName(account.Name, taken)}.csv", Header, Lines(account));
            }

            AppCsv.Add(zip, "budgets.csv", ["Category", "Tags", "Each month"],
                data.Budgets.Select(static x =>
                    new object?[] { x.Name, string.Join(", ", x.Tags), x.MonthlyLimit }));

            AppCsv.Add(zip, "rules.csv", ["Rule", "When", "Then"],
                data.Rules.Select(static x => new object?[] { x.Name, When(x), Then(x) }));
        });
    }

    /// <summary>
    /// An account's lines, first what it held before them, as a new account in YNAB starts at nothing.
    /// </summary>
    /// <param name="account">The account.</param>
    private static IEnumerable<object?[]> Lines(AppAccount account)
    {
        if (account.StartingBalance is { } balance && balance != 0 && account.Transactions.Count > 0)
        {
            yield return Line(account.Transactions[0].Date, AppBalances.Starting, null, balance);
        }

        foreach (AppTransaction transaction in account.Transactions)
        {
            string payee = transaction.Payee ?? transaction.Description;

            if (transaction.TransferAccount is not null)
            {
                payee = $"Transfer : {transaction.TransferAccount}";
            }

            yield return Line(transaction.Date, payee,
                AppTags.Append(transaction.Note, transaction.AllTags.Distinct()), transaction.Amount);
        }
    }

    /// <summary>
    /// One line, the amount in the column for the way it went.
    /// </summary>
    /// <param name="day">The day.</param>
    /// <param name="payee">Who it was with.</param>
    /// <param name="memo">Its memo, null for none.</param>
    /// <param name="amount">The amount, negative for money out.</param>
    private static object?[] Line(DateOnly day, string payee, string? memo, decimal amount)
    {
        if (amount < 0)
        {
            return [day, payee, memo, -amount, null];
        }

        return [day, payee, memo, null, amount];
    }

    /// <summary>
    /// An account's name as a file's, numbered when another has it.
    /// </summary>
    /// <param name="name">The account's name.</param>
    /// <param name="taken">The names used so far, added to.</param>
    private static string FileName(string name, HashSet<string> taken)
    {
        string safe = string.Concat(name.Select(static x =>
            char.IsLetterOrDigit(x) || x is ' ' or '-' or '(' or ')' ? x : '-')).Trim();

        string unique = safe;
        int number = 1;

        while (!taken.Add(unique))
        {
            number++;
            unique = $"{safe} {number}";
        }

        return unique;
    }

    /// <summary>
    /// What a rule looks for in words, e.g. description contains COFFEE and money out.
    /// </summary>
    /// <param name="rule">The rule.</param>
    private static string When(AppRule rule)
    {
        string joined = rule.MatchMode == RuleMatchMode.All ? " and " : " or ";

        return string.Join(joined, rule.Conditions.Select(Describe));
    }

    /// <summary>
    /// A condition in words.
    /// </summary>
    /// <param name="condition">The condition.</param>
    private static string Describe(AppRuleCondition condition)
    {
        if (condition.Field == RuleField.Type)
        {
            bool isMoneyOut = string.Equals(condition.Value, nameof(TransactionType.Debit),
                StringComparison.OrdinalIgnoreCase);

            return isMoneyOut ? "money out" : "money in";
        }

        string field = condition.Field switch
        {
            RuleField.Account => "account",
            RuleField.Amount => "amount",
            _ => "description"
        };

        string comparison = condition.Operator switch
        {
            RuleOperator.Contains => "contains",
            RuleOperator.StartsWith => "starts with",
            RuleOperator.EndsWith => "ends with",
            RuleOperator.Regex => "matches the pattern",
            RuleOperator.GreaterThan => "is over",
            RuleOperator.LessThan => "is under",
            RuleOperator.Between => "is between",
            _ => "is"
        };

        string text = $"{field} {comparison} {condition.Value}";

        if (condition.SecondValue is not null)
        {
            return $"{text} and {condition.SecondValue}";
        }

        return text;
    }

    /// <summary>
    /// What a rule does in words, e.g. tag as Eating out.
    /// </summary>
    /// <param name="rule">The rule.</param>
    private static string Then(AppRule rule) => string.Join(" and ", rule.Actions.Select(static x =>
        x.Type == RuleActionType.AddTag ? $"tag as {x.Text}" : $"note {x.Text}"));
}
