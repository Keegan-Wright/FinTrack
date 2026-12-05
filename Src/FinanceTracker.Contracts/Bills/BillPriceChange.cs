using System.ComponentModel;

namespace FinanceTracker.Contracts.Bills;

/// <summary>
/// A time a bill's price changed, e.g. £10.99 to £12.99 in March.
/// </summary>
public class BillPriceChange
{
    /// <summary>
    /// The day it was first paid at the new price, or the day the bank said the new amount starts.
    /// </summary>
    [Description("The day it was first paid at the new price")]
    public DateOnly On { get; init; }

    /// <summary>
    /// What it cost before.
    /// </summary>
    [Description("What it cost before")]
    public decimal From { get; init; }

    /// <summary>
    /// What it costs from then.
    /// </summary>
    [Description("What it costs from then")]
    public decimal To { get; init; }

    /// <summary>
    /// Whether it was worked out from payments made before price changes were kept.
    /// </summary>
    [Description("Whether it was worked out from past payments")]
    public bool FromPastPayments { get; init; }
}
