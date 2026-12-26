namespace FinanceTracker.Ai.Tools.NetWorth;

/// <summary>
/// A one-off amount the user plans to take out.
/// </summary>
/// <param name="Name">What the user calls it.</param>
/// <param name="Amount">How much, in today's money.</param>
/// <param name="Age">The age it's taken at.</param>
/// <param name="KeptAsCash">Whether it's moved to cash rather than spent.</param>
public sealed record ProjectedWithdrawal(string Name, decimal Amount, int Age, bool KeptAsCash);
