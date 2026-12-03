namespace FinanceTracker.Tests.Integration.Performance;

/// <summary>
/// A session step's measurements over every timed run.
/// </summary>
/// <param name="Name">The step.</param>
/// <param name="Runs">Each run's measurement.</param>
/// <param name="Profile">Where its time went in the browser, from one more run.</param>
public sealed record SessionStepResult(string Name, IReadOnlyList<SessionMeasurement> Runs, PageProfile Profile);
