using System.Diagnostics.CodeAnalysis;

namespace FinanceTracker.Infrastructure;

/// <summary>
/// Plaid's settings, from the <c>OPEN_BANKING_PLAID_*</c> environment variables. Banks are only offered and synced
/// through Plaid once it <see cref="IsConfigured"/>.
/// </summary>
public sealed class PlaidConfiguration
{
    /// <summary>
    /// Plaid's sandbox, where test banks and test sign ins work.
    /// </summary>
    public static readonly Uri SandboxBaseUrl = new("https://sandbox.plaid.com");

    /// <summary>
    /// Plaid's live API, for real banks.
    /// </summary>
    public static readonly Uri ProductionBaseUrl = new("https://production.plaid.com");

    /// <summary>
    /// The countries banks are offered from when none are set.
    /// </summary>
    public static readonly IReadOnlyList<string> DefaultCountries = ["US", "CA"];

    /// <summary>
    /// Plaid's API, sandbox or production.
    /// </summary>
    public Uri BaseUrl { get; init; } = SandboxBaseUrl;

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
    public IReadOnlyList<string> Countries { get; init; } = DefaultCountries;

    /// <summary>
    /// Whether the client id, secret and redirect address are all set.
    /// </summary>
    [MemberNotNullWhen(true, nameof(ClientId), nameof(Secret), nameof(AuthRedirectUrl))]
    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(ClientId)
        && !string.IsNullOrWhiteSpace(Secret)
        && AuthRedirectUrl is not null;
}
