using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.MoneyOwed;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Infrastructure.MoneyOwed;

/// <summary>
/// Money a user expects back for payments, one at a time or in bulk.
/// </summary>
internal static class MoneyExpectations
{
    /// <summary>
    /// Expects money back for <paramref name="payment"/>. Asking again for the same payment changes what's expected
    /// rather than adding another.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">Who expects it.</param>
    /// <param name="payment">The payment.</param>
    /// <param name="amount">How much, null for the whole payment.</param>
    /// <param name="from">Who from, null when it isn't said.</param>
    /// <param name="dueOn">When by, null for <see cref="ExpectedMoney.DefaultDays"/> after it was paid.</param>
    /// <param name="timeZone">Where the user is, for the day it was paid.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<ExpectedMoney> ExpectAsync(FinanceTrackerContext context, Guid userId,
        BankTransaction payment, decimal? amount, string? from, DateOnly? dueOn, TimeZoneInfo timeZone,
        CancellationToken cancellationToken)
    {
        DateOnly paidOn = payment.OccurredAt.LocalDayIn(timeZone);
        decimal expectedAmount = amount ?? -payment.Amount;
        DateOnly due = dueOn ?? paidOn.AddDays(ExpectedMoney.DefaultDays);

        ExpectedMoney? expected = await context.ExpectedMoney.OwnedBy(userId)
            .SingleOrDefaultAsync(x => x.TransactionId == payment.Id, cancellationToken);

        if (expected is null)
        {
            expected = new ExpectedMoney(userId, payment, paidOn, expectedAmount, from, due);
            context.ExpectedMoney.Add(expected);
        }
        else
        {
            expected.Change(expectedAmount, from, due);
        }

        return expected;
    }
}
