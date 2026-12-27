using FinanceTracker.Domain.OpenBanking.Accounts;

namespace FinanceTracker.Infrastructure.OtherApps;

/// <summary>
/// Suggests which of the user's accounts each of another app's is, by name, for them to check.
/// </summary>
internal static class AppAccountMatcher
{
    /// <summary>
    /// The account each goes into, in the export's order, null when none looks like it. An account is only suggested
    /// once, names that are the same before those that are alike.
    /// </summary>
    /// <param name="names">The export's accounts' names.</param>
    /// <param name="accounts">The user's accounts.</param>
    public static List<Guid?> Suggest(List<string> names, List<BankAccount> accounts)
    {
        ArgumentNullException.ThrowIfNull(names);

        Guid?[] suggested = new Guid?[names.Count];
        List<BankAccount> left = [.. accounts];

        Take(names, left, suggested, static (name, account) => name == account);

        Take(names, left, suggested, static (name, account) =>
            name.Contains(account, StringComparison.Ordinal) || account.Contains(name, StringComparison.Ordinal));

        return [.. suggested];
    }

    /// <summary>
    /// Suggests an account for each name without one that <paramref name="isMatch"/> takes.
    /// </summary>
    /// <param name="names">The export's accounts' names.</param>
    /// <param name="left">The user's accounts not suggested yet, those suggested taken out.</param>
    /// <param name="suggested">The suggestions so far, added to.</param>
    /// <param name="isMatch">Whether two names, only their letters and digits, are the same account.</param>
    private static void Take(List<string> names, List<BankAccount> left, Guid?[] suggested,
        Func<string, string, bool> isMatch)
    {
        for (int index = 0; index < names.Count; index++)
        {
            string name = Plain(names[index]);

            if (suggested[index] is not null || name.Length == 0)
            {
                continue;
            }

            BankAccount? account = left.Find(x => Plain(x.DisplayName) is { Length: > 0 } plain && isMatch(name, plain));

            if (account is not null)
            {
                suggested[index] = account.Id;
                left.Remove(account);
            }
        }
    }

    /// <summary>
    /// A name's letters and digits in upper case, so spaces and dashes don't matter.
    /// </summary>
    /// <param name="name">The name.</param>
    private static string Plain(string name) =>
        string.Concat(name.Where(char.IsLetterOrDigit)).ToUpperInvariant();
}
