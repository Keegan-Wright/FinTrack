using System.Diagnostics.CodeAnalysis;

namespace FinanceTracker.Infrastructure;

/// <summary>
/// TrueLayer's settings, from the <c>OPEN_BANKING_TRUELAYER_*</c> environment variables. They're optional, each null
/// when not set, and <see cref="IsConfigured"/> says whether they all are.
/// </summary>
public sealed class TrueLayerOpenBankingConfiguration
{
    /// <summary>
    /// TrueLayer's auth API, where users connect their banks.
    /// </summary>
    public Uri? BaseAuthUrl { get; init; }

    /// <summary>
    /// TrueLayer's data API.
    /// </summary>
    public Uri? BaseDataUrl { get; init; }

    /// <summary>
    /// Where TrueLayer sends the user back to once they've connected a bank.
    /// </summary>
    public Uri? AuthRedirectUrl { get; init; }

    /// <summary>
    /// FinTrack's client id at TrueLayer.
    /// </summary>
    public string? ClientId { get; init; }

    /// <summary>
    /// FinTrack's client secret at TrueLayer.
    /// </summary>
    public string? ClientSecret { get; init; }

    /// <summary>
    /// The address sent to TrueLayer as the user's, in the <c>x-PSU-IP</c> header.
    /// </summary>
    public required string PublicIpAddress { get; init; }

    /// <summary>
    /// Whether the addresses, client id and secret are all set. Banks are only offered and synced through TrueLayer
    /// once they are.
    /// </summary>
    [MemberNotNullWhen(true, nameof(BaseAuthUrl), nameof(BaseDataUrl), nameof(AuthRedirectUrl), nameof(ClientId),
        nameof(ClientSecret))]
    public bool IsConfigured =>
        BaseAuthUrl is not null
        && BaseDataUrl is not null
        && AuthRedirectUrl is not null
        && !string.IsNullOrWhiteSpace(ClientId)
        && !string.IsNullOrWhiteSpace(ClientSecret);
}
