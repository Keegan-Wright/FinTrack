namespace FinanceTracker.Infrastructure.OpenBanking.EnableBanking.Contracts;

/// <summary>
/// A new session, from <c>POST /sessions</c>. Its id is what the accounts are read through.
/// </summary>
public sealed record EnableBankingSession
{
    /// <summary>
    /// The session's id.
    /// </summary>
    public required string SessionId { get; init; }

    /// <summary>
    /// The accounts the user shared.
    /// </summary>
    public List<EnableBankingAccount> Accounts { get; init; } = [];

    /// <summary>
    /// The bank it's with.
    /// </summary>
    public required EnableBankingBankReference Aspsp { get; init; }

    /// <summary>
    /// What it covers and how long it lasts.
    /// </summary>
    public required EnableBankingAccess Access { get; init; }
}
