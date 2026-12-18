namespace FinanceTracker.Infrastructure.OpenBanking.Plaid.Contracts;

/// <summary>
/// Asks for a bank, for <c>POST /institutions/get_by_id</c>.
/// </summary>
public sealed record PlaidInstitutionRequest
{
    /// <summary>
    /// Plaid's id for the bank.
    /// </summary>
    public required string InstitutionId { get; init; }

    /// <summary>
    /// The countries it may be in.
    /// </summary>
    public required IReadOnlyList<string> CountryCodes { get; init; }

    /// <summary>
    /// What else to give with it.
    /// </summary>
    public PlaidInstitutionOptions? Options { get; init; }
}
