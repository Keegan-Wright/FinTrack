namespace FinanceTracker.Infrastructure.OpenBanking.EnableBanking.Contracts;

/// <summary>
/// An account shared in a session.
/// </summary>
public sealed record EnableBankingSessionAccount
{
    /// <summary>
    /// The account's id in this session, null when it can't be read.
    /// </summary>
    public string? Uid { get; init; }

    /// <summary>
    /// The account's id across sessions, the same after the consent is renewed.
    /// </summary>
    public required string IdentificationHash { get; init; }
}
