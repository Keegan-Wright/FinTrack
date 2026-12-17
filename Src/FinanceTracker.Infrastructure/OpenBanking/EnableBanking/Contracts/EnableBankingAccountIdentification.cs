namespace FinanceTracker.Infrastructure.OpenBanking.EnableBanking.Contracts;

/// <summary>
/// How a bank names an account.
/// </summary>
public sealed record EnableBankingAccountIdentification
{
    /// <summary>
    /// Its IBAN, when it has one.
    /// </summary>
    public string? Iban { get; init; }

    /// <summary>
    /// Another identifier, when there's no IBAN.
    /// </summary>
    public EnableBankingOtherIdentification? Other { get; init; }
}
