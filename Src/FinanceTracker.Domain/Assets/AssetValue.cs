namespace FinanceTracker.Domain.Assets;

/// <summary>
/// What an asset was worth from a day on, a point in its history.
/// </summary>
/// <param name="On">The day it was worth this.</param>
/// <param name="Value">What it was worth, 0 or more.</param>
public sealed record AssetValue(DateOnly On, decimal Value);
