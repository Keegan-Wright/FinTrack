namespace FinanceTracker.Infrastructure.OpenBanking.EnableBanking.Contracts;

/// <summary>
/// Turns the code the bank gave back into a session, the body of <c>POST /sessions</c>.
/// </summary>
public sealed record EnableBankingSessionRequest
{
    /// <summary>
    /// The code the bank gave back.
    /// </summary>
    public required string Code { get; init; }
}
