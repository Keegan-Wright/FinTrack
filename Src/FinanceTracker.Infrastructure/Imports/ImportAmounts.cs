using System.Globalization;
using System.Text;

namespace FinanceTracker.Infrastructure.Imports;

/// <summary>
/// Amounts as import files write them. With or without a currency sign or code and thousands separators, negative
/// with a minus or in brackets, or marked <c>CR</c> or <c>DR</c>. A comma is the decimal point only when it's
/// followed by exactly two digits at the end and there's no full stop, e.g. <c>12,50</c>.
/// </summary>
internal static class ImportAmounts
{
    /// <summary>
    /// Reads <paramref name="value"/> as an amount.
    /// </summary>
    /// <param name="value">The amount as the file writes it.</param>
    /// <param name="amount">The amount.</param>
    /// <returns>Whether it reads.</returns>
    public static bool TryParse(string? value, out decimal amount)
    {
        amount = 0;

        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        string text = value.Trim();
        bool negative = false;

        if (text.StartsWith('(') && text.EndsWith(')'))
        {
            negative = true;
            text = text[1..^1];
        }

        if (text.EndsWith("DR", StringComparison.OrdinalIgnoreCase))
        {
            negative = !negative;
            text = text[..^2];
        }
        else if (text.EndsWith("CR", StringComparison.OrdinalIgnoreCase))
        {
            text = text[..^2];
        }

        string digits = KeepNumberParts(text);

        if (digits.EndsWith('-'))
        {
            negative = !negative;
            digits = digits[..^1];
        }

        if (digits.StartsWith('-'))
        {
            negative = !negative;
            digits = digits[1..];
        }

        if (!decimal.TryParse(ToInvariant(digits), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture,
                out decimal parsed))
        {
            return false;
        }

        amount = negative ? -parsed : parsed;

        return true;
    }

    /// <summary>
    /// The digits, separators and minus signs, without currency signs, codes or spaces.
    /// </summary>
    /// <param name="text">The amount as written.</param>
    private static string KeepNumberParts(string text)
    {
        StringBuilder kept = new(text.Length);

        foreach (char character in text)
        {
            if (char.IsAsciiDigit(character) || character is '.' or ',' or '-')
            {
                kept.Append(character);
            }
        }

        return kept.ToString();
    }

    /// <summary>
    /// The number with a full stop as its decimal point and no thousands separators.
    /// </summary>
    /// <param name="digits">The digits and separators.</param>
    private static string ToInvariant(string digits)
    {
        int lastComma = digits.LastIndexOf(',');
        int lastStop = digits.LastIndexOf('.');

        // 1.234,56 writes the decimal point as a comma
        if (lastComma > lastStop && lastStop >= 0)
        {
            return digits.Replace(".", "", StringComparison.Ordinal).Replace(',', '.');
        }

        // 12,50 on its own, two digits after the only comma
        bool commaIsDecimal = lastStop < 0 && lastComma >= 0 && digits.Length - lastComma == 3 &&
                              digits.Count(static x => x == ',') == 1;

        if (commaIsDecimal)
        {
            return digits.Replace(',', '.');
        }

        return digits.Replace(",", "", StringComparison.Ordinal);
    }
}
