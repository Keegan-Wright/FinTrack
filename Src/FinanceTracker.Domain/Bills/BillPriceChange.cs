namespace FinanceTracker.Domain.Bills;

/// <summary>
/// A time a <see cref="Bill"/>'s price changed, e.g. £10.99 to £12.99 in March.
/// </summary>
/// <param name="On">The day it was first paid at the new price, or the day the bank says the new amount starts.</param>
/// <param name="From">What it cost before.</param>
/// <param name="To">What it costs from then.</param>
/// <param name="FromPastPayments">Whether it was worked out from payments made before price changes were kept, see
/// <see cref="BillPriceHistory"/>.</param>
public sealed record BillPriceChange(DateOnly On, decimal From, decimal To, bool FromPastPayments);
