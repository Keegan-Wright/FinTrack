using FinanceTracker.Contracts.OpenBanking;

namespace FinanceTracker.Client.Components.Connections;

/// <summary>
/// A connected bank and an aggregator it's renewed or authorised through.
/// </summary>
/// <param name="Connection">The connected bank.</param>
/// <param name="Aggregator">The aggregator.</param>
public sealed record BankConnectionRoute(BankConnectionSummary Connection, OpenBankingAggregator Aggregator);
