using FinanceTracker.Contracts.NetWorth;

namespace FinanceTracker.Ai.Tools.NetWorth;

/// <summary>
/// An account or card in another currency than the rest, not in the net worth as money isn't converted.
/// </summary>
/// <param name="Name">Its name.</param>
/// <param name="Kind">Account or Card.</param>
/// <param name="Amount">Its balance, in <paramref name="Currency"/>.</param>
/// <param name="Currency">The ISO 4217 code of its currency, e.g. EUR.</param>
public sealed record NetWorthOtherCurrency(string Name, NetWorthItemKind Kind, decimal Amount, string Currency);
