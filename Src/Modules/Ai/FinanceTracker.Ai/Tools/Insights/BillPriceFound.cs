using FinanceTracker.Contracts.Bills;

namespace FinanceTracker.Ai.Tools.Insights;

/// <summary>
/// A bill paid in both periods, with what a payment cost in each.
/// </summary>
/// <param name="Name">The bill, as the user calls it.</param>
/// <param name="Frequency">How often it's paid.</param>
/// <param name="Before">A payment a year earlier.</param>
/// <param name="Now">A payment in the dates looked at.</param>
/// <param name="ChangePercent">The change as a percentage of before.</param>
/// <param name="VariesWithUse">Whether its amount varies with use, so the payments are averages.</param>
public sealed record BillPriceFound(string Name, BillFrequency Frequency, decimal Before, decimal Now,
    decimal? ChangePercent, bool VariesWithUse);
