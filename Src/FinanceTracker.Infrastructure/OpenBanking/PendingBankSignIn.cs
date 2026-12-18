using FinanceTracker.Domain.OpenBanking.Connections;

namespace FinanceTracker.Infrastructure.OpenBanking;

/// <summary>
/// A sign in at a bank the user has started and not yet finished, kept until the code comes back.
/// </summary>
/// <param name="State">Sent with the sign in, and has to come back with the code.</param>
/// <param name="Aggregator">The aggregator the sign in goes through.</param>
/// <param name="ConnectionId">The connected bank being renewed or authorised as well, null for new banks.</param>
public sealed record PendingBankSignIn(string State, BankAggregator Aggregator, Guid? ConnectionId);
