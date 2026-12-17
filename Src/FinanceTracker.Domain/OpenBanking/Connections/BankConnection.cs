using System.Diagnostics.CodeAnalysis;
using FinanceTracker.Domain.Common;

namespace FinanceTracker.Domain.OpenBanking.Connections;

/// <summary>
/// A user's authorised link to a single open banking provider.
/// Holds the consented access code and scopes and the full history of issued access tokens.
/// </summary>
/// <remarks>
/// Token history grows with every refresh, load only the active token where possible
/// <c>Include(x => x.AccessTokens.Where(t => t.RevokedAt == null))</c>.
/// </remarks>
public sealed class BankConnection : AggregateRoot
{
    /// <summary>
    /// How long before consent ends the user is asked to renew it.
    /// </summary>
    public static readonly TimeSpan RenewalWindow = TimeSpan.FromDays(14);

    /// <summary>
    /// How long after the user authenticates with their bank it still releases what it only gives out then:
    /// standing orders, direct debits and transactions older than 90 days. After that it refuses them with a 403.
    /// Most banks allow about 45 minutes, a few only 5. The longer one is used, as the sync after connecting is queued
    /// behind the user's other connections and can start minutes later. Missing that sync would leave the connection
    /// without them until it's renewed, a refused fetch in the minutes between only costs a warning.
    /// </summary>
    public static readonly TimeSpan EnhancedAuthenticationWindow = TimeSpan.FromMinutes(45);

    private readonly List<string> _scopes = [];
    private readonly List<AccessToken> _accessTokens = [];

    [Obsolete("EF Use Only")]
#pragma warning disable CS8618 // EF Core sets the properties when it materialises the entity
    private BankConnection()
    {
    }
#pragma warning restore CS8618

    /// <param name="userId">The user it belongs to.</param>
    /// <param name="externalProviderId">The provider's id for the bank.</param>
    /// <param name="name">The bank's name.</param>
    /// <param name="accessCode">The code the bank gave back when the user consented.</param>
    /// <param name="scopes">What the user consented to share.</param>
    /// <param name="logo">The bank's logo.</param>
    /// <param name="consentGrantedAt">When the user consented.</param>
    /// <param name="consentExpiresAt">When the consent ends.</param>
    /// <param name="aggregator">The open banking service it goes through.</param>
    public BankConnection(Guid userId, string externalProviderId, string name, string accessCode,
        IEnumerable<string> scopes, byte[] logo, DateTime consentGrantedAt, DateTime consentExpiresAt,
        BankAggregator aggregator = BankAggregator.TrueLayer) : base(userId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(externalProviderId);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(logo);

        ExternalProviderId = externalProviderId;
        Aggregator = aggregator;
        Name = name;
        Logo = logo;
        Reauthenticate(accessCode, scopes, consentGrantedAt, consentExpiresAt);
    }

    /// <summary>
    /// The provider's id for the bank.
    /// </summary>
    public string ExternalProviderId { get; private set; }

    /// <summary>
    /// The open banking service it goes through.
    /// </summary>
    public BankAggregator Aggregator { get; private set; }

    /// <summary>
    /// The bank's name.
    /// </summary>
    public string Name { get; private set; }

    /// <summary>
    /// The code the bank gave back when the user last consented.
    /// </summary>
    public string AccessCode { get; private set; }

    /// <summary>
    /// The bank's logo.
    /// </summary>
    public byte[] Logo { get; private set; }

    /// <summary>
    /// What the user consented to share.
    /// </summary>
    public IReadOnlyCollection<string> Scopes => _scopes.AsReadOnly();

    /// <summary>
    /// Every token issued for it, see the remarks on loading them.
    /// </summary>
    public IReadOnlyCollection<AccessToken> AccessTokens => _accessTokens.AsReadOnly();

    /// <summary>
    /// When the user last granted consent.
    /// </summary>
    public DateTime ConsentGrantedAt { get; private set; }

    /// <summary>
    /// When the consent ends, as the provider reports it. The user has to renew it before then to keep syncing.
    /// </summary>
    public DateTime ConsentExpiresAt { get; private set; }

    /// <summary>
    /// The token in use, null when none is loaded or all have been revoked.
    /// </summary>
    public AccessToken? ActiveToken => _accessTokens.SingleOrDefault(x => !x.IsRevoked);

    /// <summary>
    /// Whether consent has ended, so it can't sync until the user renews it.
    /// </summary>
    /// <param name="now">The time now, in UTC.</param>
    public bool HasConsentLapsed(DateTime now) => now >= ConsentExpiresAt;

    /// <summary>
    /// Consent ends within <see cref="RenewalWindow"/>, or already has, so the user should renew it.
    /// </summary>
    /// <param name="now">The time now, in UTC.</param>
    public bool NeedsRenewal(DateTime now) => now >= ConsentExpiresAt - RenewalWindow;

    /// <summary>
    /// The user authenticated within <see cref="EnhancedAuthenticationWindow"/>, connecting or renewing, so the bank
    /// still releases standing orders and direct debits.
    /// </summary>
    /// <param name="now">The time now, in UTC.</param>
    public bool IsWithinEnhancedAuthenticationWindow(DateTime now) =>
        now < ConsentGrantedAt + EnhancedAuthenticationWindow;

    /// <summary>
    /// The refresh token to renew the consent with: the latest one issued, revoked or not, as renewing works for a
    /// while after consent has lapsed. Needs the latest token loaded.
    /// </summary>
    /// <exception cref="InvalidOperationException">No token has been issued for the connection.</exception>
    public string RefreshTokenForRenewal()
    {
        AccessToken? latest = _accessTokens.MaxBy(static x => x.IssuedAt);
        if (latest is null)
        {
            throw new InvalidOperationException($"Connection {Id} has no token to renew with.");
        }

        return latest.RefreshToken;
    }

    /// <summary>
    /// Replaces the consent for this connection. Any active token belongs to the old consent and is revoked.
    /// </summary>
    /// <param name="accessCode">The code the bank gave back when the user consented again.</param>
    /// <param name="scopes">What the user consented to share.</param>
    /// <param name="reauthenticatedAt">When the user consented again.</param>
    /// <param name="consentExpiresAt">When the new consent ends.</param>
    [MemberNotNull(nameof(AccessCode))]
    public void Reauthenticate(string accessCode, IEnumerable<string> scopes, DateTime reauthenticatedAt,
        DateTime consentExpiresAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(accessCode);
        ArgumentNullException.ThrowIfNull(scopes);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(consentExpiresAt, reauthenticatedAt);

        AccessCode = accessCode;
        ConsentGrantedAt = reauthenticatedAt;
        ConsentExpiresAt = consentExpiresAt;
        _scopes.Clear();
        _scopes.AddRange(scopes.Distinct());
        ActiveToken?.Revoke(reauthenticatedAt);
    }

    /// <summary>
    /// Records a newly issued token (code exchange or refresh), revoking the previously active one.
    /// </summary>
    /// <param name="accessToken">The new access token.</param>
    /// <param name="refreshToken">The new refresh token.</param>
    /// <param name="issuedAt">When it was issued.</param>
    /// <param name="expiresInSeconds">How long the access token lasts.</param>
    public AccessToken IssueToken(string accessToken, string refreshToken, DateTime issuedAt, int expiresInSeconds)
    {
        ActiveToken?.Revoke(issuedAt);

        AccessToken token = new(accessToken, refreshToken, issuedAt, expiresInSeconds);
        _accessTokens.Add(token);
        return token;
    }

    /// <summary>
    /// Ends the current consent, e.g. when the banking provider's consent window has elapsed.
    /// </summary>
    /// <param name="revokedAt">When it ended.</param>
    public void RevokeActiveToken(DateTime revokedAt) => ActiveToken?.Revoke(revokedAt);

    /// <summary>
    /// Since when its syncs have been failing, null while they succeed.
    /// </summary>
    public DateTime? SyncFailingSince { get; private set; }

    /// <summary>
    /// A sync failed.
    /// </summary>
    /// <param name="failedAt">When it failed.</param>
    /// <returns>Whether it has just started failing, so the user is told once rather than on every failed run.</returns>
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
}
