using System.Globalization;
using FinanceTracker.Contracts.Money;

namespace FinanceTracker.Client.Common.Components;

/// <summary>
/// Money formatting shared across the app, see <see cref="MoneyText"/>.
/// </summary>
public static class CurrencyFormatter
{
    /// <summary>
    /// <paramref name="value"/> as money in the app's culture.
    /// </summary>
    /// <param name="value">The amount.</param>
    public static string Format(decimal value) => value.ToString("C", CultureInfo.CurrentCulture);

    /// <summary>
    /// <paramref name="value"/> as money in <paramref name="currency"/>, with the app's symbol when it's the app's
    /// currency and its code otherwise, e.g. <c>EUR 12.50</c>. See <see cref="MoneyFormat"/>.
    /// </summary>
    /// <param name="value">The amount.</param>
    /// <param name="currency">Its ISO currency code, null for the app's.</param>
    public static string Format(decimal value, string? currency) => MoneyFormat.Format(value, currency);
}
