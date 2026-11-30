using System.Globalization;

namespace FinanceTracker.Contracts.Budgets;

/// <summary>
/// The month a link to the bills or budgets page opens it on.
/// </summary>
public static class MonthLink
{
    /// <summary>
    /// Its name in the address.
    /// </summary>
    public const string Name = "month";

    private const string Format = "yyyy-MM";

    /// <summary>
    /// What goes on the end of a page's address.
    /// </summary>
    /// <param name="year">The year.</param>
    /// <param name="month">The month.</param>
    public static string Write(int year, int month) =>
        $"?{Name}={new DateOnly(year, month, 1).ToString(Format, CultureInfo.InvariantCulture)}";

    /// <summary>
    /// The month in an address, null when there's none or it isn't one.
    /// </summary>
    /// <param name="value">What the address has.</param>
    /// <param name="latest">The latest month the page goes to, which later ones become.</param>
    public static DateOnly? Read(string? value, DateOnly latest)
    {
        if (!DateOnly.TryParseExact(value, Format, CultureInfo.InvariantCulture, DateTimeStyles.None,
                out DateOnly month))
        {
            return null;
        }

        return month > latest ? latest : month;
    }
}
