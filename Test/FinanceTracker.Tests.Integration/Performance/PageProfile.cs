namespace FinanceTracker.Tests.Integration.Performance;

/// <summary>
/// Where a page's time in the browser went, from loading it until nothing on it was loading.
/// </summary>
/// <param name="Name">The page.</param>
/// <param name="ByScript">The time spent in each script, e.g. the .NET runtime or the charts, most first.</param>
public sealed record PageProfile(string Name, IReadOnlyList<KeyValuePair<string, TimeSpan>> ByScript);
