namespace FinanceTracker.Infrastructure.OpenBanking.EnableBanking.Contracts;

/// <summary>
/// Starts a user's consent at their bank, the body of <c>POST /auth</c>.
/// </summary>
public sealed record EnableBankingAuthorisationRequest
{
    /// <summary>
    /// What to ask the user to share, and for how long.
    /// </summary>
    public required EnableBankingAccess Access { get; init; }

    /// <summary>
    /// The bank to consent at.
    /// </summary>
    public required EnableBankingBankReference Aspsp { get; init; }

    /// <summary>
    /// Passed back on the redirect, so the answer can be tied to the request.
    /// </summary>
    public required string State { get; init; }

    /// <summary>
    /// Where the bank sends the user back to.
    /// </summary>
    public required Uri RedirectUrl { get; init; }

    /// <summary>
    /// Whose accounts they are, <c>personal</c> or <c>business</c>.
    /// </summary>
    public required string PsuType { get; init; }
}
