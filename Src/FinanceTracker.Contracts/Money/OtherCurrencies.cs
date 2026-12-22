using System.Globalization;

namespace FinanceTracker.Contracts.Money;

/// <summary>
/// The currencies left out of totals. Money isn't converted, so only the app's currency is added up, see
/// <see cref="AppCurrency"/>.
/// </summary>
public static class OtherCurrencies
{
    /// <summary>
    /// The currencies in <paramref name="currencies"/> other than the app's, each once, in alphabetical order.
    /// </summary>
    /// <param name="currencies">ISO currency codes, e.g. of transactions or accounts.</param>
    /// <param name="culture">The culture the app's currency comes from, the current one in the app.</param>
    public static IReadOnlyList<string> Of(IEnumerable<string?> currencies, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(currencies);

        return currencies
            .Where(x => !AppCurrency.IsApps(x, culture))
            .Select(static x => x!.ToUpperInvariant())
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    /// Says money in <paramref name="currencies"/> isn't in the totals, e.g. "Money in EUR and USD isn't counted, as
    /// it isn't converted to GBP.". Empty when there's none.
    /// </summary>
    /// <param name="currencies">The currencies left out, see <see cref="Of"/>.</param>
    /// <param name="culture">The culture the app's currency comes from, the current one in the app.</param>
    public static string Note(IReadOnlyList<string> currencies, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(currencies);

        if (currencies.Count == 0)
        {
            return string.Empty;
        }

        string listed = currencies[^1];

        if (currencies.Count > 1)
        {
            listed = $"{string.Join(", ", currencies.Take(currencies.Count - 1))} and {currencies[^1]}";
        }

        string? appCurrency = AppCurrency.CodeFor(culture);

        if (appCurrency is null)
        {
            return $"Money in {listed} isn't counted, as it isn't converted.";
        }

        return $"Money in {listed} isn't counted, as it isn't converted to {appCurrency}.";
    }
}
