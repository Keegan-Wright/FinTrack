namespace FinanceTracker.Infrastructure.OpenBanking.Plaid.Contracts;

/// <summary>
/// A bank, from <c>POST /institutions/get_by_id</c>.
/// </summary>
public sealed record PlaidInstitutionDetails
{
    /// <summary>
    /// The bank.
    /// </summary>
    public required PlaidInstitution Institution { get; init; }
}
