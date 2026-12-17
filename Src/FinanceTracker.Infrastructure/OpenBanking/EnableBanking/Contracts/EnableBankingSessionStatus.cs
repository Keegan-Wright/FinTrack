namespace FinanceTracker.Infrastructure.OpenBanking.EnableBanking.Contracts;

/// <summary>
/// A session as it stands, from <c>GET /sessions/{id}</c>.
/// </summary>
public sealed record EnableBankingSessionStatus
{
    /// <summary>
    /// Its state, <c>AUTHORIZED</c> while the accounts can be read.
    /// </summary>
    public required string Status { get; init; }

    /// <summary>
    /// The accounts the user shared.
    /// </summary>
    public List<EnableBankingSessionAccount> AccountsData { get; init; } = [];

    /// <summary>
    /// The bank it's with.
    /// </summary>
    public required EnableBankingBankReference Aspsp { get; init; }

    /// <summary>
    /// What it covers and how long it lasts.
    /// </summary>
    public required EnableBankingAccess Access { get; init; }
}
