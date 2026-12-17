namespace FinanceTracker.Infrastructure.OpenBanking;

/// <summary>
/// A bank the user just consented to.
/// </summary>
/// <param name="ProviderId">The aggregator's id for the bank.</param>
/// <param name="DisplayName">The bank's name.</param>
/// <param name="LogoUri">Where the bank's logo is.</param>
/// <param name="Scopes">What the user consented to share.</param>
/// <param name="ConsentExpiresAt">When the consent ends, in UTC. Not in the future when the aggregator doesn't
/// say.</param>
public sealed record AggregatorConnection(string ProviderId, string DisplayName, string LogoUri,
    List<string> Scopes, DateTime ConsentExpiresAt);
