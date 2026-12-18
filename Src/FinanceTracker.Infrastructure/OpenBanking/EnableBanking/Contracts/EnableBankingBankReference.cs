namespace FinanceTracker.Infrastructure.OpenBanking.EnableBanking.Contracts;

/// <summary>
/// Which bank, as Enable Banking names one in a request or a session.
/// </summary>
public sealed record EnableBankingBankReference
{
    /// <summary>
    /// The bank's name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The bank's country, an ISO 3166-1 alpha-2 code.
    /// </summary>
    public required string Country { get; init; }
}
