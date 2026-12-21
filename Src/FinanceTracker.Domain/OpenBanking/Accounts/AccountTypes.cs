namespace FinanceTracker.Domain.OpenBanking.Accounts;

/// <summary>
/// What the bank's account types say about an account.
/// </summary>
public static class AccountTypes
{
    /// <summary>
    /// Whether <paramref name="accountType"/> is a savings account, e.g. <c>SAVINGS</c> or <c>BUSINESS_SAVINGS</c>.
    /// </summary>
    /// <param name="accountType">The type the bank gave, see <see cref="BankAccount.AccountType"/>.</param>
    public static bool IsSavings(string? accountType) =>
        accountType is not null && accountType.Contains("SAVINGS", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Whether <paramref name="accountType"/> is a card's, e.g. <c>CREDIT_CARD</c>, as a card is shown by its card
    /// type.
    /// </summary>
    /// <param name="accountType">The type the bank gave, see <see cref="BankAccount.AccountType"/>.</param>
    public static bool IsCard(string? accountType) =>
        accountType is not null && accountType.EndsWith("CARD", StringComparison.OrdinalIgnoreCase);
}
