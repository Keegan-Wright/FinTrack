using System.Globalization;
using FinanceTracker.Client.Common.Components;
using FinanceTracker.Contracts.Account;
using FinanceTracker.Contracts.Money;

namespace FinanceTracker.Client.Components.Accounts;

/// <summary>
/// What accounts hold together. Money isn't converted, so each currency is added up on its own.
/// </summary>
internal static class AccountTotals
{
    /// <summary>
    /// The balances added up by currency, the app's first and the rest alphabetically, e.g.
    /// <c>£1,240.50 · EUR 300.00</c>. The app's alone when every account is in it, as before currencies were told
    /// apart.
    /// </summary>
    /// <param name="accounts">The accounts.</param>
    public static string Text(IEnumerable<AccountAndTransactions> accounts)
    {
        List<AccountAndTransactions> all = accounts.ToList();

        List<AccountAndTransactions> inApps =
            all.Where(static x => AppCurrency.IsApps(x.Currency, CultureInfo.CurrentCulture)).ToList();

        IReadOnlyList<string> others =
            OtherCurrencies.Of(all.Select(static x => x.Currency), CultureInfo.CurrentCulture);

        List<string> totals = [];

        if (inApps.Count > 0 || others.Count == 0)
        {
            totals.Add(CurrencyFormatter.Format(inApps.Sum(static x => x.AccountBalance)));
        }

        foreach (string currency in others)
        {
            decimal total = all
                .Where(x => string.Equals(x.Currency, currency, StringComparison.OrdinalIgnoreCase))
                .Sum(static x => x.AccountBalance);

            totals.Add(CurrencyFormatter.Format(total, currency));
        }

        return string.Join(" · ", totals);
    }
}
