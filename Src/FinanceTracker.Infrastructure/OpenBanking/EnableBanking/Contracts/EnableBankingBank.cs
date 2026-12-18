namespace FinanceTracker.Infrastructure.OpenBanking.EnableBanking.Contracts;

/// <summary>
/// A bank Enable Banking reaches, from <c>GET /aspsps</c>.
/// </summary>
public sealed record EnableBankingBank
{
    /// <summary>
    /// The bank's name, which with <see cref="Country"/> is how Enable Banking knows it.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The bank's country, an ISO 3166-1 alpha-2 code such as <c>FI</c>.
    /// </summary>
    public required string Country { get; init; }

    /// <summary>
    /// Where the bank's logo is.
    /// </summary>
    public string? Logo { get; init; }

    /// <summary>
    /// The longest the bank's consent can last, in seconds.
    /// </summary>
    public int MaximumConsentValidity { get; init; }
}
