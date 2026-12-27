using FinanceTracker.Contracts.OtherApps;

namespace FinanceTracker.Infrastructure.OtherApps;

/// <summary>
/// The made up transactions other apps set an account's balance with. They aren't money in or out, and FinTrack has
/// the bank's own balance, so they're left out.
/// </summary>
internal static class AppBalances
{
    /// <summary>
    /// What one FinTrack writes is called, as Actual and YNAB call theirs.
    /// </summary>
    public const string Starting = "Starting Balance";

    private static readonly HashSet<string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        Starting, "Reconciliation Balance Adjustment", "Manual Balance Adjustment"
    };

    /// <summary>
    /// Whether a payee is the name of one.
    /// </summary>
    /// <param name="payee">The payee, null for none.</param>
    public static bool IsOne(string? payee) => payee is not null && Names.Contains(payee.Trim());

    /// <summary>
    /// Says how many were left out, nothing when there were none.
    /// </summary>
    /// <param name="leftOut">What's left out, added to.</param>
    /// <param name="count">How many.</param>
    public static void LeaveOut(List<AppLeftOut> leftOut, int count)
    {
        ArgumentNullException.ThrowIfNull(leftOut);

        if (count == 0)
        {
            return;
        }

        string name = count == 1 ? "1 balance" : $"{count} balances";

        leftOut.Add(new AppLeftOut
        {
            Name = name, Reason = "Starting balances and corrections aren't money in or out"
        });
    }
}
