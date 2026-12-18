namespace FinanceTracker.Infrastructure.OpenBanking.EnableBanking.Contracts;

/// <summary>
/// An account at the bank, from a new session or <c>GET /accounts/{id}/details</c>.
/// </summary>
public sealed record EnableBankingAccount
{
    /// <summary>
    /// The account's id in this session, null when it can't be read.
    /// </summary>
    public string? Uid { get; init; }

    /// <summary>
    /// The account's id across sessions, the same after the consent is renewed.
    /// </summary>
    public required string IdentificationHash { get; init; }

    /// <summary>
    /// How the bank names it, its IBAN or another identifier.
    /// </summary>
    public EnableBankingAccountIdentification? AccountId { get; init; }

    /// <summary>
    /// Its name.
    /// </summary>
    public string? Name { get; init; }

    /// <summary>
    /// More about it from the bank.
    /// </summary>
    public string? Details { get; init; }

    /// <summary>
    /// The bank's product name for it.
    /// </summary>
    public string? Product { get; init; }

    /// <summary>
    /// Its type, e.g. <c>CACC</c> for a current account, <c>SVGS</c> for savings or <c>CARD</c>.
    /// </summary>
    public required string CashAccountType { get; init; }

    /// <summary>
    /// Its ISO currency code.
    /// </summary>
    public required string Currency { get; init; }
}
