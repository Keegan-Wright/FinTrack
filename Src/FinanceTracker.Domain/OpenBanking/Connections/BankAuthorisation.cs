using System.Diagnostics.CodeAnalysis;
using FinanceTracker.Domain.Common;

namespace FinanceTracker.Domain.OpenBanking.Connections;

/// <summary>
/// A user's consent for one <see cref="BankConnection"/> through one aggregator, with the tokens issued under it. A
/// bank can be authorised through each aggregator that's set up, only one of them syncing at a time.
/// </summary>
/// <remarks>
/// Token history grows with every refresh, load only the active token where possible
/// <c>Include(x => x.AccessTokens.Where(t => t.RevokedAt == null))</c>.
/// </remarks>
public sealed class BankAuthorisation : Entity
{
    private readonly List<string> _scopes = [];
    private readonly List<AccessToken> _accessTokens = [];

    [Obsolete("EF Use Only")]
#pragma warning disable CS8618 // EF Core sets the properties when it materialises the entity
    private BankAuthorisation()
    {
    }
#pragma warning restore CS8618

    /// <param name="aggregator">The open banking service it goes through.</param>
    /// <param name="externalProviderId">The aggregator's id for the bank.</param>
    /// <param name="accessCode">The code the bank gave back when the user consented.</param>
    /// <param name="scopes">What the user consented to share.</param>
    /// <param name="consentGrantedAt">When the user consented.</param>
    /// <param name="consentExpiresAt">When the consent ends.</param>
    internal BankAuthorisation(BankAggregator aggregator, string externalProviderId, string accessCode,
        IEnumerable<string> scopes, DateTime consentGrantedAt, DateTime consentExpiresAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(externalProviderId);

        Aggregator = aggregator;
        ExternalProviderId = externalProviderId;
        Reauthenticate(accessCode, scopes, consentGrantedAt, consentExpiresAt);
    }

    /// <summary>
    /// The open banking service it goes through.
    /// </summary>
    public BankAggregator Aggregator { get; private set; }

    /// <summary>
    /// The aggregator's id for the bank.
    /// </summary>
    public string ExternalProviderId { get; private set; }

    /// <summary>
    /// The code the bank gave back when the user last consented.
    /// </summary>
    public string AccessCode { get; private set; }

    /// <summary>
    /// What the user consented to share.
    /// </summary>
    public IReadOnlyCollection<string> Scopes => _scopes.AsReadOnly();

    /// <summary>
    /// Every token issued under it, see the remarks on loading them.
    /// </summary>
    public IReadOnlyCollection<AccessToken> AccessTokens => _accessTokens.AsReadOnly();

    /// <summary>
    /// When the user last granted consent.
    /// </summary>
    public DateTime ConsentGrantedAt { get; private set; }

    /// <summary>
    /// When the consent ends, as the aggregator reports it. The user has to renew it before then to keep syncing
    /// through it.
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
    /// Consent ends within <see cref="BankConnection.RenewalWindow"/>, or already has, so the user should renew it.
    /// </summary>
    /// <param name="now">The time now, in UTC.</param>
    public bool NeedsRenewal(DateTime now) => now >= ConsentExpiresAt - BankConnection.RenewalWindow;

    /// <summary>
    /// The user authenticated within <see cref="BankConnection.EnhancedAuthenticationWindow"/>, connecting or
    /// renewing, so the bank still releases standing orders and direct debits.
    /// </summary>
    /// <param name="now">The time now, in UTC.</param>
    public bool IsWithinEnhancedAuthenticationWindow(DateTime now) =>
        now < ConsentGrantedAt + BankConnection.EnhancedAuthenticationWindow;

    /// <summary>
    /// The refresh token to renew the consent with. It's the latest one issued, revoked or not, as renewing works for
    /// a while after consent has lapsed. Needs the latest token loaded.
    /// </summary>
    /// <exception cref="InvalidOperationException">No token has been issued under it.</exception>
    public string RefreshTokenForRenewal()
    {
        AccessToken? latest = _accessTokens.MaxBy(static x => x.IssuedAt);

        if (latest is null)
        {
            throw new InvalidOperationException($"Authorisation {Id} has no token to renew with.");
        }

        return latest.RefreshToken;
    }

    /// <summary>
    /// Replaces the consent. Any active token belongs to the old consent and is revoked.
    /// </summary>
    /// <param name="accessCode">The code the bank gave back when the user consented again.</param>
    /// <param name="scopes">What the user consented to share.</param>
    /// <param name="reauthenticatedAt">When the user consented again.</param>
    /// <param name="consentExpiresAt">When the new consent ends.</param>
    [MemberNotNull(nameof(AccessCode))]
    internal void Reauthenticate(string accessCode, IEnumerable<string> scopes, DateTime reauthenticatedAt,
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

#if DEBUG
    /// <summary>
    /// Moves when the consent ends, for the Debug page to show a consent ending or ended. Debug builds only.
    /// </summary>
    /// <param name="consentExpiresAt">When it ends now.</param>
    public void MoveConsentEndForTesting(DateTime consentExpiresAt) => ConsentExpiresAt = consentExpiresAt;

#endif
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
    /// Ends the current consent, e.g. when the aggregator's consent window has elapsed.
    /// </summary>
    /// <param name="revokedAt">When it ended.</param>
    public void RevokeActiveToken(DateTime revokedAt) => ActiveToken?.Revoke(revokedAt);
}
