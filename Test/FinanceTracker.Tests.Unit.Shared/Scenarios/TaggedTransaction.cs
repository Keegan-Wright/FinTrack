using FinanceTracker.Domain.OpenBanking.Transactions;

namespace FinanceTracker.Tests.Unit.Shared.Scenarios;

/// <summary>
/// A transaction to import and the tag its owner gave it.
/// </summary>
/// <param name="Details">What the provider reports.</param>
/// <param name="Tag">The tag, by its scenario name, or null for none.</param>
public sealed record TaggedTransaction(TransactionDetails Details, string? Tag);
