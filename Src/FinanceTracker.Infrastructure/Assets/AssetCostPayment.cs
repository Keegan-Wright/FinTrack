using FinanceTracker.Domain.OpenBanking.Transactions;

namespace FinanceTracker.Infrastructure.Assets;

/// <summary>
/// A transaction counted as a cost of an asset, marked as one or paying a bill that is.
/// </summary>
/// <param name="AssetId">The asset.</param>
/// <param name="Transaction">The transaction.</param>
/// <param name="BillName">The bill it pays that's a cost of the asset, null when it's marked itself.</param>
internal sealed record AssetCostPayment(Guid AssetId, BankTransaction Transaction, string? BillName);
