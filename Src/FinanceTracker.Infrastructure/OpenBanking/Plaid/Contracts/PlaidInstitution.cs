namespace FinanceTracker.Infrastructure.OpenBanking.Plaid.Contracts;

/// <summary>
/// A bank.
/// </summary>
public sealed record PlaidInstitution
{
    /// <summary>
    /// Plaid's id for it.
    /// </summary>
    public required string InstitutionId { get; init; }

    /// <summary>
    /// Its name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Its logo, a base64 PNG, null when Plaid has none.
    /// </summary>
    public string? Logo { get; init; }
}
