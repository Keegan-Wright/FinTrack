using System.ComponentModel;

namespace FinanceTracker.Contracts.TaxYears;

/// <summary>
/// What the user paid into an ISA asset in a tax year from somewhere FinTrack doesn't see, see
/// <c>ChangeIsaPaidElsewhereValidator</c>.
/// </summary>
public class ChangeIsaPaidElsewhere
{
    /// <summary>
    /// What was paid in, 0 for none.
    /// </summary>
    [Description("What was paid in from elsewhere, 0 for none")]
    public decimal Amount { get; set; }
}
