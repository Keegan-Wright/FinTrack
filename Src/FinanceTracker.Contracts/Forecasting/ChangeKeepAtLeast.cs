using System.ComponentModel;

namespace FinanceTracker.Contracts.Forecasting;

/// <summary>
/// What the user wants to keep at least, taken off before safe to spend. Validate it with
/// <see cref="Validation.ChangeKeepAtLeastValidator"/>.
/// </summary>
public class ChangeKeepAtLeast
{
    /// <summary>
    /// The amount, 0 for nothing.
    /// </summary>
    [Description("What to keep at least, 0 for nothing")]
    public decimal Amount { get; set; }
}
