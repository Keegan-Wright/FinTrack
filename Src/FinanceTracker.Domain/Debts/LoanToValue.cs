namespace FinanceTracker.Domain.Debts;

/// <summary>
/// How much of a property a mortgage owes, as a percentage of its value, and how much more paying off reaches the next
/// band down. Lenders price deals by band, so a lower one can mean a better rate.
/// </summary>
/// <param name="Percent">What's owed as a percentage of the property's value, to 2 places.</param>
/// <param name="NextBand">The next band down, e.g. 75 for 75%, null when it's already in the lowest.</param>
/// <param name="ToNextBand">How much more to pay off to reach <paramref name="NextBand"/>, null with no band to
/// reach.</param>
public sealed record LoanToValue(decimal Percent, int? NextBand, decimal? ToNextBand)
{
    /// <summary>
    /// The bands lenders usually price at, as percentages, lowest first.
    /// </summary>
    public static IReadOnlyList<int> Bands { get; } = [60, 75, 80, 85, 90, 95];

    /// <summary>
    /// The loan to value of owing <paramref name="owed"/> on a property worth <paramref name="value"/>. Null when the
    /// property's worth nothing, as there's no percentage of it.
    /// </summary>
    /// <param name="owed">What's owed.</param>
    /// <param name="value">What the property's worth.</param>
    public static LoanToValue? Of(decimal owed, decimal value)
    {
        if (value <= 0)
        {
            return null;
        }

        decimal left = Math.Max(0, owed);
        decimal percent = left / value * 100;

        // A loan exactly at a band is in it, so the next one down is the highest below
        int? nextBand = null;

        foreach (int band in Bands)
        {
            if (band < percent)
            {
                nextBand = band;
            }
        }

        if (nextBand is not { } next)
        {
            return new LoanToValue(Math.Round(percent, 2), null, null);
        }

        // Rounded up to the penny, so paying it does reach the band
        decimal toNext = Math.Ceiling((left - value * next / 100) * 100) / 100;

        return new LoanToValue(Math.Round(percent, 2), next, toNext);
    }
}
