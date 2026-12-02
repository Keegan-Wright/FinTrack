namespace FinanceTracker.Tests.Integration.Performance;

/// <summary>
/// One call a page makes to the server.
/// </summary>
/// <param name="Group">The page that makes it.</param>
/// <param name="Name">What it's for.</param>
/// <param name="Path">Where it goes.</param>
/// <param name="Body">What's posted, null for a GET.</param>
public sealed record PerformanceCall(string Group, string Name, string Path, object? Body);
