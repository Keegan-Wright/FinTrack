using FinanceTracker.Domain.OpenBanking.Accounts;

namespace FinanceTracker.Infrastructure.OpenBanking;

/// <summary>
/// An account at the bank, as an aggregator reports it.
/// </summary>
/// <param name="ExternalId">The aggregator's id for the account.</param>
/// <param name="AccountType">Its type, e.g. <c>TRANSACTION</c> or <c>SAVINGS</c>.</param>
/// <param name="DisplayName">Its name.</param>
/// <param name="Currency">Its ISO currency code.</param>
/// <param name="Identifier">Its sort code and number or IBAN, null when the bank doesn't give them.</param>
public sealed record AggregatorAccount(string ExternalId, string AccountType, string DisplayName, string Currency,
    AccountIdentifier? Identifier);
