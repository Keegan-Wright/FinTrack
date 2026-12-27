using System.ComponentModel;

namespace FinanceTracker.Contracts.OtherApps;

/// <summary>
/// A budget another app's export brings over.
/// </summary>
public class AppImportBudget
{
    /// <summary>
    /// Its name.
    /// </summary>
    [Description("The budget's name")]
    public required string Name { get; init; }

    /// <summary>
    /// How much it allows each month.
    /// </summary>
    [Description("How much it allows each month")]
    public decimal MonthlyLimit { get; init; }
}
