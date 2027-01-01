namespace FinanceTracker.Domain.PayPeriods;

/// <summary>
/// A payment from the payer of a pay already being followed, see <see cref="PaySchedule.Update"/>.
/// </summary>
/// <param name="On">The day it came in where the user is.</param>
/// <param name="Amount">How much.</param>
public sealed record ReceivedPay(DateOnly On, decimal Amount);
