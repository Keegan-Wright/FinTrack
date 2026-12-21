using FinanceTracker.Contracts.Places;
using FinanceTracker.Contracts.Reports.Inflation;
using FinanceTracker.Domain.PayPeriods;
using FinanceTracker.Domain.Places;

namespace FinanceTracker.Infrastructure.Reports;

/// <summary>
/// The places in the inflation report, by the average a visit. The headline puts the visits made now at both averages,
/// so going more often isn't a rise.
/// </summary>
/// <param name="Headline">What the visits cost, null when no place was visited often enough.</param>
/// <param name="Compared">The places visited often enough in both periods, the most spent first.</param>
internal sealed record InflationPlaces(InflationFigure? Headline, List<InflationPlace> Compared)
{
    /// <param name="spending">What was spent, and where, over both periods. Payments of bills are left out.</param>
    /// <param name="namer">How the user names places.</param>
    /// <param name="periods">The periods.</param>
    public static InflationPlaces Build(IReadOnlyCollection<PlaceSpend> spending, PlaceNamer namer,
        InflationPeriods periods)
    {
        List<PlaceSummary> now = VisitedOften(spending, namer, periods.From, periods.To);

        Dictionary<string, PlaceSummary> earlier = VisitedOften(spending, namer, periods.EarlierFrom, periods.EarlierTo)
            .ToDictionary(static x => PlaceNames.Key(x.Name));

        List<InflationPlace> compared = [];
        decimal visitsBefore = 0m;
        decimal visitsNow = 0m;

        foreach (PlaceSummary place in now)
        {
            if (!earlier.TryGetValue(PlaceNames.Key(place.Name), out PlaceSummary? before))
            {
                continue;
            }

            compared.Add(new InflationPlace
            {
                Name = place.Name,
                Visits = place.Visits,
                VisitsBefore = before.Visits,
                Before = before.Average,
                Now = place.Average
            });

            visitsBefore += before.Spent / before.Visits * place.Visits;
            visitsNow += place.Spent;
        }

        if (compared.Count == 0)
        {
            return new InflationPlaces(null, compared);
        }

        InflationFigure headline = new()
        {
            Before = Math.Round(visitsBefore, 2, MidpointRounding.AwayFromZero), Now = visitsNow
        };

        return new InflationPlaces(headline, compared);
    }

    /// <summary>
    /// The places with at least <see cref="InflationWording.FewestVisits"/> visits from <paramref name="from"/> to
    /// <paramref name="to"/>, the most spent first.
    /// </summary>
    /// <param name="spending">What was spent, and where.</param>
    /// <param name="namer">How the user names places.</param>
    /// <param name="from">The first day.</param>
    /// <param name="to">The last day.</param>
    private static List<PlaceSummary> VisitedOften(IEnumerable<PlaceSpend> spending, PlaceNamer namer, DateOnly from,
        DateOnly to)
    {
        PayPeriod period = new(from, to, to.Year, to.Month);

        return PlaceSums.Build([period], spending, namer).Places
            .Where(static x => x.Visits >= InflationWording.FewestVisits)
            .ToList();
    }
}
