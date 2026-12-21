using FinanceTracker.Infrastructure.Common.Accounts;

namespace FinanceTracker.Ai.Tools;

/// <summary>
/// Accounts in words, with their bank as accounts can share a name.
/// </summary>
internal static class AccountLabel
{
    /// <summary>
    /// An account in words, e.g. <c>Everyday account (Example Bank, shared by Jane Doe)</c>.
    /// </summary>
    /// <param name="account">The account.</param>
    public static string For(AccountInfo account)
    {
        List<string> details = [account.Bank];

        if (account.CardEnding is { Length: > 0 } ending)
        {
            details.Add($"card ending {ending}");
        }

        if (account.SharedBy is { Length: > 0 } sharedBy)
        {
            details.Add($"shared by {sharedBy}");
        }

        return $"{account.Name} ({string.Join(", ", details)})";
    }
}
