namespace FinanceTracker.Ai.Tools.Accounts;

/// <summary>
/// The standing orders and direct debits on the user's own accounts, by who they pay.
/// </summary>
/// <param name="Payments">The payments, at most <see cref="ToolText.MostRows"/>.</param>
/// <param name="MoreThanShown">Whether there were more than shown.</param>
/// <param name="Note">How up to date they are, or that there are none.</param>
/// <param name="Link">The FinTrack page to check them on.</param>
public sealed record RegularPaymentList(List<RegularPaymentFound> Payments, bool MoreThanShown, string Note,
    string Link)
{
    /// <summary>
    /// The accounts it's narrowed to, null for all.
    /// </summary>
    public List<string>? OnAccounts { get; init; }
}
