namespace FinanceTracker.Domain.OpenBanking.Connections;

/// <summary>
/// The open banking service a connection reaches its bank through.
/// </summary>
public enum BankAggregator
{
    /// <summary>
    /// TrueLayer.
    /// </summary>
    TrueLayer = 0,

    /// <summary>
    /// Enable Banking.
    /// </summary>
    EnableBanking = 1,

    /// <summary>
    /// Plaid.
    /// </summary>
    Plaid = 2
}
