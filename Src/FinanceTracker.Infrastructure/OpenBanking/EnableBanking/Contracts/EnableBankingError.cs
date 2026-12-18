namespace FinanceTracker.Infrastructure.OpenBanking.EnableBanking.Contracts;

/// <summary>
/// Why Enable Banking refused a request.
/// </summary>
public sealed record EnableBankingError
{
    /// <summary>
    /// What went wrong.
    /// </summary>
    public string? Message { get; init; }

    /// <summary>
    /// Its code, e.g. <c>EXPIRED_SESSION</c>.
    /// </summary>
    public string? Error { get; init; }
}
