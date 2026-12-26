using FinanceTracker.Domain.Assets;

namespace FinanceTracker.Domain.NetWorth.Projections;

/// <summary>
/// A one-off amount the user plans to take out, e.g. a house deposit or a pension's tax-free cash.
/// </summary>
/// <param name="Name">What the user calls it.</param>
/// <param name="Amount">How much, in today's money.</param>
/// <param name="Age">The age they take it, on the month they reach it.</param>
/// <param name="TakenFrom">The kind of asset it comes from. Cash covers what the rest can't.</param>
/// <param name="IsKeptAsCash">Whether it's moved to cash rather than spent.</param>
public sealed record ProjectionWithdrawal(string Name, decimal Amount, int Age, AssetKind TakenFrom,
    bool IsKeptAsCash);
