using FinanceTracker.Contracts.Bills;

namespace FinanceTracker.Ai.Tools.Insights;

/// <summary>
/// A bill paid in only one of the periods, so with nothing to compare.
/// </summary>
/// <param name="Name">The bill, as the user calls it.</param>
/// <param name="Frequency">How often it's paid.</param>
/// <param name="Amount">Its last payment.</param>
public sealed record OtherBillFound(string Name, BillFrequency Frequency, decimal Amount);
