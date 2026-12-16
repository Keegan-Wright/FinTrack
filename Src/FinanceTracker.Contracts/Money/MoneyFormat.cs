using System.Globalization;

namespace FinanceTracker.Contracts.Money;

/// <summary>
/// Money as people read it. In the app's currency with the culture's symbol, e.g. <c>£12.50</c>, and in any other
/// with its code where the symbol goes, e.g. <c>EUR 12.50</c>, as the code can't be mistaken for another currency.
/// </summary>
public static class MoneyFormat
{
    /// <summary>
    /// <paramref name="amount"/> in <paramref name="currency"/>, in the current culture.
    /// </summary>
    /// <param name="amount">The amount.</param>
    /// <param name="currency">Its ISO currency code, null for the app's.</param>
    /// <param name="format">A currency format, <c>C</c> with pence or <c>C0</c> without.</param>
    public static string Format(decimal amount, string? currency, string format = "C") =>
        Format(amount, currency, CultureInfo.CurrentCulture, format);

    /// <summary>
    /// <paramref name="amount"/> in <paramref name="currency"/>, in <paramref name="culture"/>.
    /// </summary>
    /// <param name="amount">The amount.</param>
    /// <param name="currency">Its ISO currency code, null for the app's.</param>
    /// <param name="culture">The culture whose numbers and symbol it uses.</param>
    /// <param name="format">A currency format, <c>C</c> with pence or <c>C0</c> without.</param>
    public static string Format(decimal amount, string? currency, CultureInfo culture, string format = "C")
    {
        ArgumentNullException.ThrowIfNull(culture);

        if (AppCurrency.IsApps(currency, culture))
        {
            return amount.ToString(format, culture);
        }

        NumberFormatInfo numbers = (NumberFormatInfo)culture.NumberFormat.Clone();
        numbers.CurrencySymbol = currency!.Trim().ToUpperInvariant();
        numbers.CurrencyPositivePattern = SpacedPositive(numbers.CurrencyPositivePattern);
        numbers.CurrencyNegativePattern = SpacedNegative(numbers.CurrencyNegativePattern);

        return amount.ToString(format, numbers);
    }

    /// <summary>
    /// The positive pattern with a space between the code and the number, e.g. <c>EUR 12.50</c> not <c>EUR12.50</c>.
    /// </summary>
    /// <param name="pattern">The culture's pattern.</param>
    private static int SpacedPositive(int pattern) => pattern switch
    {
        // $n becomes $ n
        0 => 2,

        // n$ becomes n $
        1 => 3,

        _ => pattern
    };

    /// <summary>
    /// The negative pattern with a space between the code and the number, e.g. <c>-EUR 12.50</c>.
    /// </summary>
    /// <param name="pattern">The culture's pattern.</param>
    private static int SpacedNegative(int pattern) => pattern switch
    {
        // ($n) becomes ($ n)
        0 => 14,

        // -$n becomes -$ n
        1 => 9,

        // $-n becomes $ -n
        2 => 12,

        // $n- becomes $ n-
        3 => 11,

        // (n$) becomes (n $)
        4 => 15,

        // -n$ becomes -n $
        5 => 8,

        // n-$ becomes n- $
        6 => 13,

        // n$- becomes n $-
        7 => 10,

        _ => pattern
    };
}
