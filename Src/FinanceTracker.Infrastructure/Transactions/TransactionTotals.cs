using System.Globalization;
using FinanceTracker.Contracts.Money;
using FinanceTracker.Domain.OpenBanking.Transactions;

namespace FinanceTracker.Infrastructure.Transactions;

/// <summary>
/// Which transactions are added into totals. Money isn't converted, so those in another currency than the app's are
/// left out, as are transfers, see <see cref="AppCurrency"/>.
/// </summary>
internal static class TransactionTotals
{
    extension(ITransactionFacts transaction)
    {
        /// <summary>
        /// Whether it's in the app's currency, so can be added to other amounts.
        /// </summary>
        public bool IsInAppCurrency => AppCurrency.IsApps(transaction.Currency, CultureInfo.CurrentCulture);

        /// <summary>
        /// Whether it's added into income and spending totals, not a transfer and in the app's currency.
        /// </summary>
        public bool CountsInTotals => transaction.CountsAsIncomeOrSpending && transaction.IsInAppCurrency;
    }

    extension<T>(IEnumerable<T> transactions) where T : ITransactionFacts
    {
        /// <summary>
        /// Those in the app's currency, for totals and for the calculations whose sums and limits are in it.
        /// </summary>
        public IEnumerable<T> InAppCurrency() => transactions.Where(static x => x.IsInAppCurrency);
    }
}
