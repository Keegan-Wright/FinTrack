using System.Text.Json.Serialization;

namespace FinanceTracker.Contracts.OpenBanking;

/// <summary>
/// An open banking service banks are connected through.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<OpenBankingAggregator>))]
public enum OpenBankingAggregator
{
    /// <summary>
    /// TrueLayer.
    /// </summary>
    TrueLayer,

    /// <summary>
    /// Enable Banking.
    /// </summary>
    EnableBanking,

    /// <summary>
    /// Plaid.
    /// </summary>
    Plaid
}
