namespace FinanceTracker.Contracts.Assets;

/// <summary>
/// What an <see cref="Asset"/> is.
/// </summary>
public enum AssetKind
{
    /// <summary>
    /// A home or other property.
    /// </summary>
    Property = 1,

    /// <summary>
    /// A pension pot.
    /// </summary>
    Pension = 2,

    /// <summary>
    /// Shares, funds or other investments.
    /// </summary>
    Investments = 3,

    /// <summary>
    /// A car or other vehicle.
    /// </summary>
    Vehicle = 4,

    /// <summary>
    /// Cash or savings held somewhere FinTrack doesn't sync.
    /// </summary>
    Cash = 5,

    /// <summary>
    /// Anything else of value.
    /// </summary>
    Other = 6
}
