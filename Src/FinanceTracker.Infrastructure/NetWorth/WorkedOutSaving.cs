namespace FinanceTracker.Infrastructure.NetWorth;

/// <summary>
/// What the user saved a month on average, from their transactions.
/// </summary>
/// <param name="Monthly">The average a month, null without any transactions.</param>
/// <param name="Months">How many months it comes from, up to 12.</param>
internal sealed record WorkedOutSaving(decimal? Monthly, int Months)
{
    /// <summary>
    /// None, for a user with no transactions in the last 12 months.
    /// </summary>
    public static WorkedOutSaving None { get; } = new(null, 0);
}
