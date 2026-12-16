using System.Collections.Concurrent;
using System.Globalization;

namespace FinanceTracker.Contracts.Money;

/// <summary>
/// The currency the app's culture implies, e.g. GBP for en-GB. Totals are in it and money shows with its symbol. Money
/// in any other currency isn't converted, it shows with its code instead.
/// </summary>
public static class AppCurrency
{
    // By culture name, as working it out looks the region up
    private static readonly ConcurrentDictionary<string, string?> Codes = new(StringComparer.Ordinal);

    /// <summary>
    /// The app's currency code, e.g. GBP, null when the culture names no country, as the invariant culture doesn't.
    /// </summary>
    public static string? Code => CodeFor(CultureInfo.CurrentCulture);

    /// <summary>
    /// The currency code <paramref name="culture"/> implies, null when it names no country.
    /// </summary>
    /// <param name="culture">The culture.</param>
    public static string? CodeFor(CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);

        return Codes.GetOrAdd(culture.Name, static name => RegionCode(name));
    }

    /// <summary>
    /// Whether money in <paramref name="currency"/> is in the app's currency. With no currency, or when the app's
    /// isn't known, it's taken to be, as everything was before currencies were told apart.
    /// </summary>
    /// <param name="currency">An ISO currency code, e.g. EUR.</param>
    public static bool IsApps(string? currency) => IsApps(currency, CultureInfo.CurrentCulture);

    /// <summary>
    /// Whether money in <paramref name="currency"/> is in the currency <paramref name="culture"/> implies.
    /// </summary>
    /// <param name="currency">An ISO currency code, e.g. EUR.</param>
    /// <param name="culture">The culture.</param>
    public static bool IsApps(string? currency, CultureInfo culture)
    {
        if (string.IsNullOrWhiteSpace(currency))
        {
            return true;
        }

        string? code = CodeFor(culture);

        if (code is null)
        {
            return true;
        }

        return string.Equals(currency.Trim(), code, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The currency of the country a culture names, null when it names none.
    /// </summary>
    /// <param name="cultureName">The culture's name, e.g. en-GB.</param>
    private static string? RegionCode(string cultureName)
    {
        if (cultureName.Length == 0)
        {
            return null;
        }

        try
        {
            return new RegionInfo(cultureName).ISOCurrencySymbol;
        }
        catch (ArgumentException)
        {
            // A language with no country, e.g. en
            return null;
        }
    }
}
