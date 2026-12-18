namespace FinanceTracker.Contracts.OpenBanking;

/// <summary>
/// A bank that can be connected, through one aggregator. A bank offered by several is listed once for each.
/// </summary>
public sealed record OpenBankingProvider
{
    /// <summary>
    /// The aggregator's id for the bank, passed back in <see cref="ProviderSetupUrl.ProviderIds"/>.
    /// </summary>
    public required string ProviderId { get; init; }

    /// <summary>
    /// The bank's name as shown to users.
    /// </summary>
    public required string DisplayName { get; init; }

    /// <summary>
    /// The bank's country, an ISO 3166-1 alpha-2 code such as <c>gb</c>.
    /// </summary>
    public required string Country { get; init; }

    /// <summary>
    /// Where the bank's logo is hosted.
    /// </summary>
    public required string LogoUrl { get; init; }

    /// <summary>
    /// The data scopes the bank supports (e.g. <c>accounts</c>, <c>transactions</c>), passed back in
    /// <see cref="ProviderSetupUrl.Scopes"/>.
    /// </summary>
    public IReadOnlyList<string> Scopes { get; init; } = [];

    /// <summary>
    /// The aggregator it's connected through, passed back in <see cref="ProviderSetupUrl.Aggregator"/>.
    /// </summary>
    public OpenBankingAggregator Aggregator { get; init; }

    /// <summary>
    /// Whether it has to be connected on its own. Otherwise it can be chosen with other banks from the same
    /// aggregator, and the user consents to them all at once.
    /// </summary>
    public bool ConnectsOnItsOwn { get; init; }

    /// <summary>
    /// Whether it stands for any bank, the user picking theirs on the aggregator's own page. Such a choice is listed
    /// first and kept whatever's searched for.
    /// </summary>
    public bool StandsForAnyBank { get; init; }
}
