using System.Diagnostics.CodeAnalysis;

namespace FinanceTracker.Infrastructure;

/// <summary>
/// Plaid's settings, from the <c>OPEN_BANKING_PLAID_*</c> environment variables. Banks are only offered and synced
/// through Plaid once it <see cref="IsConfigured"/>.
/// </summary>
public sealed class PlaidConfiguration
{
    /// <summary>
    /// Plaid's API, its sandbox or production address.
    /// </summary>
    public Uri? BaseUrl { get; init; }

    /// <summary>
    /// FinTrack's client id at Plaid.
    /// </summary>
    public string? ClientId { get; init; }

    /// <summary>
    /// FinTrack's secret at Plaid, the one for <see cref="BaseUrl"/>'s environment.
    /// </summary>
    public string? Secret { get; init; }

    /// <summary>
    /// Where Plaid sends the user back to once they've finished signing in.
    /// </summary>
    public Uri? AuthRedirectUrl { get; init; }

    /// <summary>
    /// The countries to offer banks from, ISO 3166-1 alpha-2 codes.
    /// </summary>
    public IReadOnlyList<string> Countries { get; init; } = [];

    /// <summary>
    /// Whether the address, client id, secret, redirect address and countries are all set.
    /// </summary>
    [MemberNotNullWhen(true, nameof(BaseUrl), nameof(ClientId), nameof(Secret), nameof(AuthRedirectUrl))]
    public bool IsConfigured =>
        BaseUrl is not null
        && !string.IsNullOrWhiteSpace(ClientId)
        && !string.IsNullOrWhiteSpace(Secret)
        && AuthRedirectUrl is not null
        && Countries.Count > 0;
}
