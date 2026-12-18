namespace FinanceTracker.Infrastructure.OpenBanking.Plaid.Contracts;

/// <summary>
/// What else to give with a bank.
/// </summary>
public sealed record PlaidInstitutionOptions
{
    /// <summary>
    /// Its logo, colours and address too.
    /// </summary>
    public bool IncludeOptionalMetadata { get; init; }
}
