using System.Diagnostics.CodeAnalysis;

namespace FinanceTracker.Infrastructure;

/// <summary>
/// Enable Banking's settings, from the <c>OPEN_BANKING_ENABLE_BANKING_*</c> environment variables. Banks are only
/// offered and synced through Enable Banking once it <see cref="IsConfigured"/>.
/// </summary>
public sealed class EnableBankingConfiguration
{
    /// <summary>
    /// Enable Banking's API, the same for sandbox and live applications.
    /// </summary>
    public static readonly Uri DefaultBaseUrl = new("https://api.enablebanking.com");

    /// <summary>
    /// Enable Banking's API, only ever another address in tests.
    /// </summary>
    public Uri BaseUrl { get; init; } = DefaultBaseUrl;

    /// <summary>
    /// FinTrack's application id at Enable Banking, given when its certificate is registered.
    /// </summary>
    public string? ApplicationId { get; init; }

    /// <summary>
    /// The private key, in PEM, that the registered certificate is for. Every request is signed with it.
    /// </summary>
    public string? PrivateKeyPem { get; init; }

    /// <summary>
    /// Where the bank sends the user back to once they've consented. It has to be one of the application's
    /// redirect addresses at Enable Banking.
    /// </summary>
    public Uri? AuthRedirectUrl { get; init; }

    /// <summary>
    /// The countries to offer banks from, ISO 3166-1 alpha-2 codes. Every country Enable Banking covers when empty.
    /// </summary>
    public IReadOnlyList<string> Countries { get; init; } = [];

    /// <summary>
    /// Whether the application id, private key and redirect address are all set.
    /// </summary>
    [MemberNotNullWhen(true, nameof(ApplicationId), nameof(PrivateKeyPem), nameof(AuthRedirectUrl))]
    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(ApplicationId)
        && !string.IsNullOrWhiteSpace(PrivateKeyPem)
        && AuthRedirectUrl is not null;
}
