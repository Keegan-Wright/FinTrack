using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Transactions;

namespace FinanceTracker.Domain.Assets;

/// <summary>
/// Money a linked transaction moved into an asset, or out of it, on a day. See <see cref="AssetPayment"/>.
/// </summary>
/// <param name="On">The day, where the user is.</param>
/// <param name="Amount">What it added to the asset's value, negative for money taken out.</param>
public sealed record AssetMovement(DateOnly On, decimal Amount)
{
    /// <summary>
    /// What <paramref name="transaction"/> moved. Money out of the account went into the asset, so it adds to its
    /// value, and money in came out of it, so it takes value off.
    /// </summary>
    /// <param name="transaction">The linked transaction.</param>
    /// <param name="timeZone">Where the user is, for its day.</param>
    public static AssetMovement Of(BankTransaction transaction, TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(transaction);

        return new AssetMovement(transaction.OccurredAt.LocalDayIn(timeZone), -transaction.Amount);
    }
}
