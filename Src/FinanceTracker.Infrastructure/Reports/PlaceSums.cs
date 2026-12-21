using FinanceTracker.Contracts.Places;
using FinanceTracker.Domain.PayPeriods;
using FinanceTracker.Domain.Places;

namespace FinanceTracker.Infrastructure.Reports;

/// <summary>
/// Builds the Places report, grouping spending by place as the user names them, see <see cref="PlaceNamer"/>.
/// </summary>
internal static class PlaceSums
{
    /// <summary>
    /// Each place spent at in <paramref name="months"/>, the most spent first. Spending outside them is left out.
    /// </summary>
    /// <param name="months">Every month in the dates, oldest first.</param>
    /// <param name="spending">What was spent, and where.</param>
    /// <param name="namer">How the user names places.</param>
    public static PlacesReport Build(IReadOnlyList<PayPeriod> months, IEnumerable<PlaceSpend> spending,
        PlaceNamer namer)
    {
        // The same shop comes up again and again, so each description is named once
        Dictionary<string, string> bankNames = new(StringComparer.Ordinal);
        List<PlacedSpend> placed = [];

        foreach (PlaceSpend spend in spending)
        {
            int month = MonthOf(months, spend.Day);

            if (month < 0)
            {
                continue;
            }

            if (!bankNames.TryGetValue(spend.Description, out string? bankName))
            {
                bankName = PlaceNames.Name(spend.Description);
                bankNames[spend.Description] = bankName;
            }

            placed.Add(new PlacedSpend(bankName, namer.Renamed(bankName), month, spend));
        }

        List<PlaceSummary> places = placed
            .GroupBy(static x => PlaceNames.Key(x.Name))
            .Select(x => Summary(x.ToList(), months.Count))
            .OrderByDescending(static x => x.Spent)
            .ThenBy(static x => x.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        return new PlacesReport
        {
            Months = [.. months.Select(CategoryTrendLines.ToReportPeriod)],
            Places = places
        };
    }

    /// <summary>
    /// One place's summary.
    /// </summary>
    /// <param name="spends">What was spent there.</param>
    /// <param name="monthCount">How many months the report covers.</param>
    private static PlaceSummary Summary(List<PlacedSpend> spends, int monthCount)
    {
        decimal[] monthly = new decimal[monthCount];

        foreach (PlacedSpend spend in spends)
        {
            monthly[spend.Month] += spend.Spend.Spent;
        }

        decimal spent = spends.Sum(static x => x.Spend.Spent);

        // Names that only differ in case are one place, shown as it's most often written
        string name = spends.GroupBy(static x => x.Name, StringComparer.Ordinal)
            .OrderByDescending(static x => x.Count())
            .ThenBy(static x => x.Key, StringComparer.Ordinal)
            .First().Key;

        return new PlaceSummary
        {
            Name = name,
            Visits = spends.Count,
            Spent = spent,
            Average = Math.Round(spent / spends.Count, 2, MidpointRounding.AwayFromZero),
            LastVisit = spends.Max(static x => x.Spend.Day),
            Monthly = monthly,
            BankNames =
            [
                .. spends.Select(static x => x.BankName)
                    .Distinct(StringComparer.Ordinal)
                    .Order(StringComparer.CurrentCultureIgnoreCase)
            ],
            IsRenamed = spends.Exists(static x => !string.Equals(x.BankName, x.Name, StringComparison.Ordinal))
        };
    }

    /// <summary>
    /// Which of <paramref name="months"/> <paramref name="day"/> is in, -1 for none.
    /// </summary>
    /// <param name="months">The months, oldest first.</param>
    /// <param name="day">The day.</param>
    private static int MonthOf(IReadOnlyList<PayPeriod> months, DateOnly day)
    {
        for (int index = 0; index < months.Count; index++)
        {
            if (months[index].Contains(day))
            {
                return index;
            }
        }

        return -1;
    }
}
