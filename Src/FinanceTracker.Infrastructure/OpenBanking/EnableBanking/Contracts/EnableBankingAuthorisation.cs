namespace FinanceTracker.Infrastructure.OpenBanking.EnableBanking.Contracts;

/// <summary>
/// A started consent, from <c>POST /auth</c>.
/// </summary>
public sealed record EnableBankingAuthorisation
{
    /// <summary>
    /// Where the user signs in to their bank.
    /// </summary>
    public required string Url { get; init; }
}
