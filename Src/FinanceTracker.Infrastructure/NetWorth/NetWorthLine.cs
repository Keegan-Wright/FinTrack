using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Domain.Debts;
using FinanceTracker.Infrastructure.Assets;

namespace FinanceTracker.Infrastructure.NetWorth;

/// <summary>
/// One line of the latest net worth with what it came from, for the projection to carry forward.
/// </summary>
/// <param name="Item">The line as shown.</param>
/// <param name="AccountId">The account or card, null for a debt or asset.</param>
/// <param name="Debt">The debt, null for anything else.</param>
/// <param name="Asset">The asset, null for anything else.</param>
internal sealed record NetWorthLine(NetWorthItem Item, Guid? AccountId, Debt? Debt, ValuedAsset? Asset);
