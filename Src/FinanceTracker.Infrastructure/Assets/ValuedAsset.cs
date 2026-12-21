using FinanceTracker.Domain.Assets;
using FinanceTracker.Infrastructure.Sharing;

namespace FinanceTracker.Infrastructure.Assets;

/// <summary>
/// An asset as the user sees it, with what its linked transactions and payday lines moved in or out, which its value
/// counts.
/// </summary>
/// <param name="Visible">The asset, and how the user sees it.</param>
/// <param name="Movements">What its linked transactions and payday lines moved, see <see cref="AssetMovement"/>.
/// </param>
/// <param name="PaydayPayments">The payday lines among <paramref name="Movements"/>, whoever's payday.</param>
internal sealed record ValuedAsset(VisibleItem<Asset> Visible, IReadOnlyList<AssetMovement> Movements,
    IReadOnlyList<PaydayPayment> PaydayPayments)
{
    /// <summary>
    /// The asset.
    /// </summary>
    public Asset Asset => Visible.Item;

    /// <summary>
    /// What it was worth at the end of <paramref name="day"/>, null before it was first valued. See
    /// <see cref="Asset.ValueOn(DateOnly, IReadOnlyCollection{AssetMovement})"/>.
    /// </summary>
    /// <param name="day">The day.</param>
    public decimal? ValueOn(DateOnly day) => Asset.ValueOn(day, Movements);

    /// <summary>
    /// The days its worth changed, oldest first. Each value's day, and each day money moved from its first value on.
    /// </summary>
    public IReadOnlyList<DateOnly> ChangedOn()
    {
        DateOnly from = Asset.ValuedFrom;

        return Asset.Values.Select(static x => x.On)
            .Union(Movements.Select(static x => x.On).Where(x => x >= from))
            .Order()
            .ToList();
    }
}
