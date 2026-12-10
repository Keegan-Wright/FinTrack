using FinanceTracker.Contracts.TaxYears;

namespace FinanceTracker.Tests.Unit.Client.TaxYears;

/// <summary>
/// Tax years for the tax year tests.
/// </summary>
internal static class TaxYearSummaries
{
    /// <summary>
    /// The 2026 to 2027 tax year, current. £15,000 paid into a cash ISA of £20,000, and £400 interest of £1,000, half
    /// of it on a joint account.
    /// </summary>
    public static TaxYearSummary Current() => new()
    {
        StartYear = 2026,
        Start = new DateOnly(2026, 4, 6),
        End = new DateOnly(2027, 4, 5),
        IsCurrent = true,
        IsaAllowance = 20_000m,
        IsaPaidIn = 15_000m,
        IsaAccounts = [new TaxYearAccount { AccountId = Guid.NewGuid(), Name = "Cash ISA", Amount = 15_000m }],
        SavingsAllowance = 1_000m,
        InterestEarned = 400m,
        InterestAccounts =
        [
            new TaxYearAccount { AccountId = Guid.NewGuid(), Name = "Saver", Amount = 200m },
            new TaxYearAccount { AccountId = Guid.NewGuid(), Name = "Joint saver", Amount = 200m, IsJoint = true }
        ]
    };

    /// <summary>
    /// The 2025 to 2026 tax year, over, with no ISAs marked and £1,200 interest of £1,000.
    /// </summary>
    public static TaxYearSummary Before() => new()
    {
        StartYear = 2025,
        Start = new DateOnly(2025, 4, 6),
        End = new DateOnly(2026, 4, 5),
        IsCurrent = false,
        IsaAllowance = 20_000m,
        IsaPaidIn = 0m,
        IsaAccounts = [],
        SavingsAllowance = 1_000m,
        InterestEarned = 1_200m,
        InterestAccounts = [new TaxYearAccount { AccountId = Guid.NewGuid(), Name = "Saver", Amount = 1_200m }]
    };
}
