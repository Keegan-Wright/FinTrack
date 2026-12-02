namespace FinanceTracker.Tests.Integration.Performance;

/// <summary>
/// How long something took over several runs.
/// </summary>
/// <param name="Group">The page it's for, or Browser.</param>
/// <param name="Name">What was timed.</param>
/// <param name="Median">The middle run.</param>
/// <param name="Slowest">The slowest run.</param>
/// <param name="Bytes">How much the response was, null for a page.</param>
public sealed record PerformanceResult(string Group, string Name, TimeSpan Median, TimeSpan Slowest, long? Bytes);
