using FinanceTracker.Domain.OpenBanking.Accounts;

namespace FinanceTracker.Infrastructure.OpenBanking;

/// <summary>
/// A credit or charge card at the bank.
/// </summary>
/// <param name="ExternalId">The aggregator's id for the card.</param>
/// <param name="AccountType">How it's shown alongside accounts, e.g. <c>CREDIT_CARD</c>.</param>
/// <param name="DisplayName">Its name.</param>
/// <param name="Currency">Its ISO currency code.</param>
/// <param name="Details">Its network, type, number and holder.</param>
public sealed record AggregatorCard(string ExternalId, string AccountType, string DisplayName, string Currency,
    CardDetails Details);
