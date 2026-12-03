using Microsoft.Playwright;

namespace FinanceTracker.Tests.Integration.Performance;

/// <summary>
/// One thing the user does in the session, see <see cref="SessionTests"/>.
/// </summary>
/// <param name="Name">What they do.</param>
/// <param name="RunAsync">Does it and waits until nothing on the page is loading. Given which run it is.</param>
public sealed record SessionStep(string Name, Func<IPage, int, Task> RunAsync);
