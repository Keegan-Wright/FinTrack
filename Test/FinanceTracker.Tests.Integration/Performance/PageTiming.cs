namespace FinanceTracker.Tests.Integration.Performance;

/// <summary>
/// How long a page took to reach each stage, the middle of several runs, each from when the browser asked for it.
/// </summary>
/// <param name="Name">The page.</param>
/// <param name="Shown">Until the server's page was first painted.</param>
/// <param name="Interactive">Until the app was running in the browser.</param>
/// <param name="Loaded">Until nothing on the page was loading.</param>
/// <param name="SlowestLoaded">The slowest run until nothing was loading.</param>
public sealed record PageTiming(string Name, TimeSpan Shown, TimeSpan Interactive, TimeSpan Loaded,
    TimeSpan SlowestLoaded);
