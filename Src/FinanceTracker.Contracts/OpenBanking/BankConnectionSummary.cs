namespace FinanceTracker.Contracts.OpenBanking;

/// <summary>
/// One of the user's connected banks and how long its consent lasts.
/// </summary>
public sealed record BankConnectionSummary
{
    /// <summary>
    /// The connection's id, for <see cref="Services.IOpenBankingService.GetRenewalUrlAsync"/>.
    /// </summary>
    public required Guid ConnectionId { get; init; }

    /// <summary>
    /// The bank's name as shown to users.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The bank's logo image, stored when it was connected.
    /// </summary>
    public required byte[] Logo { get; init; }

    /// <summary>
    /// When the last of its consents ends, as the aggregators report it.
    /// </summary>
    public required DateTime ConsentExpiresAt { get; init; }

    /// <summary>
    /// Whether the consent needs renewing, worked out from <see cref="ConsentExpiresAt"/>.
    /// </summary>
    public required ConsentState ConsentState { get; init; }

    /// <summary>
    /// Whether the user has paused its syncs, so it isn't synced or counted as needing renewal.
    /// </summary>
    public bool SyncPaused { get; init; }

    /// <summary>
    /// When its standing orders and direct debits were last fetched, null when they never have been, as for a
    /// connection with only cards. Banks only release them just after the user authenticates, so they're as of the
    /// last connect or renewal.
    /// </summary>
    public DateTime? RecurringPaymentsUpdatedAt { get; init; }

    /// <summary>
    /// Its consent through each aggregator, each renewed on its own.
    /// </summary>
    public IReadOnlyList<BankAuthorisationSummary> Authorisations { get; init; } = [];

    /// <summary>
    /// The aggregators set up that it isn't authorised through yet, so could be.
    /// </summary>
    public IReadOnlyList<OpenBankingAggregator> CanAlsoConnectThrough { get; init; } = [];
}
