namespace FinanceTracker.Tests.Integration.Performance;

/// <summary>
/// What the app's container has used, see <see cref="PerformanceImage.UsageAsync"/>.
/// </summary>
/// <param name="Cpu">The CPU time used since it started.</param>
/// <param name="MemoryBytes">The memory it uses now, without the file cache Linux can free.</param>
public sealed record ServerUsage(TimeSpan Cpu, long MemoryBytes);
