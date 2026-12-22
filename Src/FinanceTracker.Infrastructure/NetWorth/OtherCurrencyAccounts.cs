using System.Globalization;
using FinanceTracker.Contracts.Money;
using FinanceTracker.Domain.OpenBanking.Accounts;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Infrastructure.NetWorth;

/// <summary>
/// The accounts in another currency than the app's. Money isn't converted, so their balances are left out of net worth
/// and listed apart, see <see cref="AppCurrency"/>.
/// </summary>
internal static class OtherCurrencyAccounts
{
    /// <summary>
    /// Those of <paramref name="accounts"/> in another currency.
    /// </summary>
    /// <param name="accounts">The accounts.</param>
    public static HashSet<Guid> Of(IEnumerable<BankAccount> accounts) =>
    [
        .. accounts
            .Where(static x => !AppCurrency.IsApps(x.Currency, CultureInfo.CurrentCulture))
            .Select(static x => x.Id)
    ];

    /// <summary>
    /// Those of <paramref name="accountIds"/> in another currency, reading only their currency.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="accountIds">The accounts.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<HashSet<Guid>> LoadAsync(FinanceTrackerContext context, IEnumerable<Guid> accountIds,
        CancellationToken cancellationToken)
    {
        List<Guid> ids = accountIds.Distinct().ToList();

        if (ids.Count == 0)
        {
            return [];
        }

        var currencies = await context.BankAccounts.AsNoTracking()
            .Where(x => ids.Contains(x.Id))
            .Select(static x => new { x.Id, x.Currency })
            .ToListAsync(cancellationToken);

        return
        [
            .. currencies
                .Where(static x => !AppCurrency.IsApps(x.Currency, CultureInfo.CurrentCulture))
                .Select(static x => x.Id)
        ];
    }
}
