namespace FinanceTracker.Infrastructure.OpenBanking.Plaid.Contracts;

/// <summary>
/// Asks for a link, for <c>POST /link/token/create</c>. With an access token it signs the user in again
/// to the bank already connected, otherwise to one they pick.
/// </summary>
public sealed record PlaidLinkTokenRequest
{
    /// <summary>
    /// FinTrack's name, as Plaid shows it.
    /// </summary>
    public required string ClientName { get; init; }

    /// <summary>
    /// The language Plaid's page is shown in, e.g. <c>en</c>.
    /// </summary>
    public required string Language { get; init; }

    /// <summary>
    /// The countries banks are offered from, ISO 3166-1 alpha-2 codes.
    /// </summary>
    public required IReadOnlyList<string> CountryCodes { get; init; }

    /// <summary>
    /// The user.
    /// </summary>
    public required PlaidLinkUser User { get; init; }

    /// <summary>
    /// What's read from the bank, left out when signing in again.
    /// </summary>
    public IReadOnlyList<string>? Products { get; init; }

    /// <summary>
    /// How transactions are read, left out when signing in again as it can't be changed then.
    /// </summary>
    public PlaidLinkTransactions? Transactions { get; init; }

    /// <summary>
    /// The connection to sign in to again, null for a new one.
    /// </summary>
    public string? AccessToken { get; init; }

    /// <summary>
    /// Makes it a link to Plaid's own page.
    /// </summary>
    public required PlaidHostedLink HostedLink { get; init; }
}
