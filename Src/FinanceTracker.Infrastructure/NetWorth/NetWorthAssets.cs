using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Infrastructure.Assets;

namespace FinanceTracker.Infrastructure.NetWorth;

/// <summary>
/// Adds the user's assets to their net worth, each from the day of its first value, with what linked transactions
/// moved in or out. Assets aren't in the stored daily totals, so a new value counts straight away and a deleted asset
/// leaves no trace.
/// </summary>
internal static class NetWorthAssets
{
    /// <summary>
    /// <paramref name="history"/> with the assets' values added to each day's assets. A day an asset's worth changed
    /// that has no net worth of its own gets one, the last known balances carried forward, so the change shows on its
    /// day.
    /// </summary>
    /// <param name="history">The user's net worth, oldest first.</param>
    /// <param name="assets">The assets the user sees.</param>
    public static List<NetWorthPoint> AddTo(List<NetWorthPoint> history, IReadOnlyCollection<ValuedAsset> assets)
    {
        if (assets.Count == 0)
        {
            return history;
        }

        Dictionary<DateOnly, NetWorthPoint> byDay = history.ToDictionary(static x => x.Date);

        List<DateOnly> days = history.Select(static x => x.Date)
            .Union(assets.SelectMany(static x => x.ChangedOn()))
            .Order()
            .ToList();

        List<NetWorthPoint> combined = [];
        NetWorthPoint? lastKnown = null;

        foreach (DateOnly day in days)
        {
            if (byDay.TryGetValue(day, out NetWorthPoint? known))
            {
                lastKnown = known;
            }

            combined.Add(WithAssets(lastKnown, day, ValueOn(assets, day)));
        }

        return combined;
    }

    /// <summary>
    /// What the assets were worth together at the end of <paramref name="day"/>, those not yet valued left out.
    /// </summary>
    /// <param name="assets">The assets the user sees.</param>
    /// <param name="day">The day.</param>
    public static decimal ValueOn(IEnumerable<ValuedAsset> assets, DateOnly day) =>
        assets.Sum(x => x.ValueOn(day) ?? 0);

    /// <summary>
    /// The day's net worth with the assets' value added.
    /// </summary>
    /// <param name="known">The last net worth known by the day, null before there's one.</param>
    /// <param name="day">The day.</param>
    /// <param name="assetsValue">What the assets were worth that day.</param>
    private static NetWorthPoint WithAssets(NetWorthPoint? known, DateOnly day, decimal assetsValue)
    {
        decimal assets = assetsValue;
        decimal liabilities = 0;
        bool isDerived = false;
        bool isStale = false;

        if (known is not null)
        {
            assets += known.Assets;
            liabilities = known.Liabilities;
            isDerived = known.IsDerived;
            isStale = known.IsStale;
        }

        return new NetWorthPoint
        {
            Date = day,
            Assets = assets,
            Liabilities = liabilities,
            NetWorth = assets - liabilities,
            IsDerived = isDerived,
            IsStale = isStale
        };
    }
}
