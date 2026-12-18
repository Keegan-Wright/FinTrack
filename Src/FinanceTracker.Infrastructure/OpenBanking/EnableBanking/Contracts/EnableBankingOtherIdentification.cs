namespace FinanceTracker.Infrastructure.OpenBanking.EnableBanking.Contracts;

/// <summary>
/// An identifier other than an IBAN.
/// </summary>
public sealed record EnableBankingOtherIdentification
{
    /// <summary>
    /// The identifier.
    /// </summary>
    public required string Identification { get; init; }

    /// <summary>
    /// What kind it is, e.g. <c>BBAN</c>.
    /// </summary>
    public required string SchemeName { get; init; }
}
