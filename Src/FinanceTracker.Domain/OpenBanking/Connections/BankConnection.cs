using FinanceTracker.Domain.Common;

namespace FinanceTracker.Domain.OpenBanking.Connections;

/// <summary>
/// A user's link to one bank, through one or more aggregators. Each holds its own consent and tokens, a
/// <see cref="BankAuthorisation"/>, and the bank's accounts are shared between them. Only one syncs at a time,
/// <see cref="Syncing"/>, the others standing in when its consent lapses.
/// </summary>
/// <remarks>
/// Token history grows with every refresh, load only the active tokens where possible
/// <c>Include(x => x.Authorisations).ThenInclude(x => x.AccessTokens.Where(t => t.RevokedAt == null))</c>.
/// </remarks>
public sealed class BankConnection : AggregateRoot
{
    /// <summary>
    /// How long before consent ends the user is asked to renew it.
    /// </summary>
    public static readonly TimeSpan RenewalWindow = TimeSpan.FromDays(14);

    /// <summary>
    /// How long after the user authenticates with their bank it still releases what it only gives out then.
    /// Standing orders, direct debits and transactions older than 90 days. After that it refuses them with a 403.
    /// Most banks allow about 45 minutes, a few only 5. The longer one is used, as the sync after connecting is queued
    /// behind the user's other connections and can start minutes later. Missing that sync would leave the connection
    /// without them until it's renewed, a refused fetch in the minutes between only costs a warning.
    /// </summary>
    public static readonly TimeSpan EnhancedAuthenticationWindow = TimeSpan.FromMinutes(45);

    private readonly List<BankAuthorisation> _authorisations = [];

    // An empty logo is stored encrypted as nothing, which EF reads back as null
    private byte[]? _logo;

    [Obsolete("EF Use Only")]
#pragma warning disable CS8618 // EF Core sets the properties when it materialises the entity
    private BankConnection()
    {
    }
#pragma warning restore CS8618

    /// <param name="userId">The user it belongs to.</param>
    /// <param name="externalProviderId">The aggregator's id for the bank.</param>
    /// <param name="name">The bank's name.</param>
    /// <param name="accessCode">The code the bank gave back when the user consented.</param>
    /// <param name="scopes">What the user consented to share.</param>
    /// <param name="logo">The bank's logo.</param>
    /// <param name="consentGrantedAt">When the user consented.</param>
    /// <param name="consentExpiresAt">When the consent ends.</param>
    /// <param name="aggregator">The open banking service it was first connected through, which syncs it.</param>
    public BankConnection(Guid userId, string externalProviderId, string name, string accessCode,
        IEnumerable<string> scopes, byte[] logo, DateTime consentGrantedAt, DateTime consentExpiresAt,
        BankAggregator aggregator = BankAggregator.TrueLayer) : base(userId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(logo);

        Name = name;
        Logo = logo;
        SyncsThrough = aggregator;
        Authorise(aggregator, externalProviderId, accessCode, scopes, consentGrantedAt, consentExpiresAt);
    }

    /// <summary>
    /// The bank's name.
    /// </summary>
    public string Name { get; private set; }

    /// <summary>
    /// The bank's logo, empty when the aggregator has none.
    /// </summary>
    public byte[] Logo
    {
        get => _logo ?? [];
        private set => _logo = value;
    }

    /// <summary>
    /// The aggregator it syncs through, one of <see cref="Authorisations"/>.
    /// </summary>
    public BankAggregator SyncsThrough { get; private set; }

    /// <summary>
    /// Its consent through each aggregator, see the remarks on loading their tokens.
    /// </summary>
    public IReadOnlyCollection<BankAuthorisation> Authorisations => _authorisations.AsReadOnly();

    /// <summary>
    /// The authorisation it syncs through, see <see cref="SyncsThrough"/>.
    /// </summary>
    public BankAuthorisation Syncing => _authorisations.Single(x => x.Aggregator == SyncsThrough);

    /// <summary>
    /// When the last of its consents ends, when it stops syncing unless the user renews one.
    /// </summary>
    public DateTime ConsentExpiresAt => _authorisations.Max(static x => x.ConsentExpiresAt);

    /// <summary>
    /// Since when its syncs have been failing, null while they succeed.
    /// </summary>
    public DateTime? SyncFailingSince { get; private set; }

    /// <summary>
    /// Whether the user has paused its syncs. Its data stays, and nothing is fetched or asked to be renewed until
    /// they resume it.
    /// </summary>
    public bool SyncPaused { get; private set; }

    /// <summary>
    /// Whether every consent has ended, so it can't sync until the user renews one.
    /// </summary>
    /// <param name="now">The time now, in UTC.</param>
    public bool HasConsentLapsed(DateTime now) => _authorisations.TrueForAll(x => x.HasConsentLapsed(now));

    /// <summary>
    /// Its last consent ends within <see cref="RenewalWindow"/>, or already has, so the user should renew one.
    /// </summary>
    /// <param name="now">The time now, in UTC.</param>
    public bool NeedsRenewal(DateTime now) => now >= ConsentExpiresAt - RenewalWindow;

    /// <summary>
    /// The authorisation through <paramref name="aggregator"/>, null when it isn't authorised through it.
    /// </summary>
    /// <param name="aggregator">The aggregator.</param>
    public BankAuthorisation? AuthorisationThrough(BankAggregator aggregator) =>
        _authorisations.SingleOrDefault(x => x.Aggregator == aggregator);

    /// <summary>
    /// Records the user's consent through <paramref name="aggregator"/>, renewing it when they'd already given one
    /// through it, otherwise adding it beside the others.
    /// </summary>
    /// <param name="aggregator">The open banking service it goes through.</param>
    /// <param name="externalProviderId">The aggregator's id for the bank.</param>
    /// <param name="accessCode">The code the bank gave back when the user consented.</param>
    /// <param name="scopes">What the user consented to share.</param>
    /// <param name="consentGrantedAt">When the user consented.</param>
    /// <param name="consentExpiresAt">When the consent ends.</param>
    /// <returns>The authorisation, to issue its tokens.</returns>
    public BankAuthorisation Authorise(BankAggregator aggregator, string externalProviderId, string accessCode,
        IEnumerable<string> scopes, DateTime consentGrantedAt, DateTime consentExpiresAt)
    {
        BankAuthorisation? existing = AuthorisationThrough(aggregator);

        if (existing is not null)
        {
            existing.Reauthenticate(accessCode, scopes, consentGrantedAt, consentExpiresAt);

            return existing;
        }

        BankAuthorisation authorisation = new(aggregator, externalProviderId, accessCode, scopes, consentGrantedAt,
            consentExpiresAt);

        _authorisations.Add(authorisation);

        return authorisation;
    }

    /// <summary>
    /// Moves syncing to another authorisation when the one syncing can't, as its consent has lapsed or it has no
    /// active token. Of the others that can, the one whose consent lasts longest takes over. It stays put when none
    /// can.
    /// Needs the active tokens loaded.
    /// </summary>
    /// <param name="now">The time now, in UTC.</param>
    /// <returns>Whether it moved.</returns>
    public bool ChooseSyncing(DateTime now)
    {
        if (CanSync(Syncing, now))
        {
            return false;
        }

        BankAuthorisation? standIn = _authorisations
            .Where(x => CanSync(x, now))
            .MaxBy(static x => x.ConsentExpiresAt);

        if (standIn is null)
        {
            return false;
        }

        SyncsThrough = standIn.Aggregator;

        return true;
    }

    /// <summary>
    /// Ends each consent that has lapsed, revoking its active token.
    /// </summary>
    /// <param name="now">The time now, in UTC.</param>
    public void RevokeLapsed(DateTime now)
    {
        foreach (BankAuthorisation authorisation in _authorisations.Where(x => x.HasConsentLapsed(now)))
        {
            authorisation.RevokeActiveToken(now);
        }
    }

    /// <summary>
    /// A sync failed.
    /// </summary>
    /// <param name="failedAt">When it failed.</param>
    /// <returns>Whether it has just started failing, so the user is told once rather than on every failed
    /// run.</returns>
    public bool RecordSyncFailed(DateTime failedAt)
    {
        if (SyncFailingSince is not null)
        {
            return false;
        }

        SyncFailingSince = failedAt;

        return true;
    }

    /// <summary>
    /// A sync succeeded, so a failure after it is news again.
    /// </summary>
    public void RecordSyncSucceeded() => SyncFailingSince = null;

    /// <summary>
    /// Stops syncing it until <see cref="ResumeSync"/>, keeping everything already synced.
    /// </summary>
    public void PauseSync() => SyncPaused = true;

    /// <summary>
    /// Syncs it again after <see cref="PauseSync"/>. A failure from before the pause is forgotten, so one after it
    /// is news.
    /// </summary>
    public void ResumeSync()
    {
        SyncPaused = false;
        SyncFailingSince = null;
    }

    /// <summary>
    /// Whether <paramref name="authorisation"/> can sync. Its consent lasts and it has an active token.
    /// </summary>
    /// <param name="authorisation">The authorisation.</param>
    /// <param name="now">The time now, in UTC.</param>
    private static bool CanSync(BankAuthorisation authorisation, DateTime now) =>
        !authorisation.HasConsentLapsed(now) && authorisation.ActiveToken is not null;
}
