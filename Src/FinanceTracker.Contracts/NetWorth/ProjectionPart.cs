namespace FinanceTracker.Contracts.NetWorth;

/// <summary>
/// One part of what takes net worth from today's to a projection's end.
/// </summary>
/// <param name="Name">What it is, e.g. <c>Paid into your assets</c>.</param>
/// <param name="Detail">What it covers.</param>
/// <param name="Amount">How much it adds, below 0 when it takes away.</param>
public sealed record ProjectionPart(string Name, string Detail, decimal Amount);
