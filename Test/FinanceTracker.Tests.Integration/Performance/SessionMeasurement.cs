namespace FinanceTracker.Tests.Integration.Performance;

/// <summary>
/// One run of a session step.
/// </summary>
/// <param name="Time">How long it took in the browser.</param>
/// <param name="ServerCpu">The CPU time the app used for it, null without an image.</param>
/// <param name="ServerMemoryBytes">The app's memory after it, null without an image.</param>
/// <param name="Database">The statements the app ran for it.</param>
public sealed record SessionMeasurement(TimeSpan Time, TimeSpan? ServerCpu, long? ServerMemoryBytes,
    DatabaseUsage Database);
