namespace FinanceTracker.Infrastructure.OpenBanking.EnableBanking.Contracts;

/// <summary>
/// The banks Enable Banking reaches.
/// </summary>
public sealed record EnableBankingBankList
{
    /// <summary>
    /// The banks.
    /// </summary>
    public List<EnableBankingBank> Aspsps { get; init; } = [];
}
