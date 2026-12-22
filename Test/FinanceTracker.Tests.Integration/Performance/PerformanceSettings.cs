using System.Globalization;

namespace FinanceTracker.Tests.Integration.Performance;

/// <summary>
/// How big a history to measure with and how often, from the environment, see <see cref="PerformanceTests"/>.
/// </summary>
public static class PerformanceSettings
{
    /// <summary>
    /// The variable giving how many transactions the made up history has.
    /// </summary>
    public const string TransactionsVariable = "FINTRACK_PERF_TRANSACTIONS";

    /// <summary>
    /// The variable giving how many times each call and page is timed.
    /// </summary>
    public const string RunsVariable = "FINTRACK_PERF_RUNS";

    /// <summary>
    /// The variable giving how many times slower than this machine the browser's CPU runs, as a phone would.
    /// </summary>
    public const string CpuSlowdownVariable = "FINTRACK_PERF_CPU_SLOWDOWN";

    /// <summary>
    /// The variable that, set to true, profiles each page's CPU once more after timing it, see
    /// <see cref="BrowserProfile"/>.
    /// </summary>
    public const string ProfileVariable = "FINTRACK_PERF_PROFILE";

    /// <summary>
    /// The variable naming a built Docker image to time the pages on instead, e.g. <c>fintrack:perf-aot</c>, see
    /// <see cref="PerformanceImage"/>.
    /// </summary>
    public const string ImageVariable = "FINTRACK_PERF_IMAGE";

    /// <summary>
    /// The variable giving how many transactions the session's heavy user has.
    /// </summary>
    public const string SessionTransactionsVariable = "FINTRACK_PERF_SESSION_TRANSACTIONS";

    /// <summary>
    /// The variable giving how many years the session's heavy user's history goes back.
    /// </summary>
    public const string SessionYearsVariable = "FINTRACK_PERF_SESSION_YEARS";

    /// <summary>
    /// The variable giving how many accounts the session's heavy user has.
    /// </summary>
    public const string SessionAccountsVariable = "FINTRACK_PERF_SESSION_ACCOUNTS";

    /// <summary>
    /// The variable giving how many times the session is timed.
    /// </summary>
    public const string SessionRunsVariable = "FINTRACK_PERF_SESSION_RUNS";

    /// <summary>
    /// How many transactions the made up history has, 10,000 when not set.
    /// </summary>
    public static int Transactions => Number(TransactionsVariable, 10_000);

    /// <summary>
    /// How many transactions the session's heavy user has, 100,000 when not set.
    /// </summary>
    public static int SessionTransactions => Number(SessionTransactionsVariable, 100_000);

    /// <summary>
    /// How many years the session's heavy user's history goes back, 10 when not set.
    /// </summary>
    public static int SessionYears => Number(SessionYearsVariable, 10);

    /// <summary>
    /// How many accounts the session's heavy user has, 8 when not set, at least 2.
    /// </summary>
    public static int SessionAccounts => Math.Max(2, Number(SessionAccountsVariable, 8));

    /// <summary>
    /// How many times the session is timed, 3 when not set. A first run before them warms up.
    /// </summary>
    public static int SessionRuns => Number(SessionRunsVariable, 3);

    /// <summary>
    /// How many times each call and page is timed, 5 when not set. The first of each isn't counted, it warms up.
    /// </summary>
    public static int Runs => Number(RunsVariable, 5);

    /// <summary>
    /// How many times slower the browser's CPU runs, 4 when not set, about a mid range phone.
    /// </summary>
    public static int CpuSlowdown => Number(CpuSlowdownVariable, 4);

    /// <summary>
    /// Whether each page's CPU is profiled too, off when not set.
    /// </summary>
    public static bool Profile => Flag(ProfileVariable);

    /// <summary>
    /// The Docker image to time the pages on, null for the app the tests run.
    /// </summary>
    public static string? Image =>
        Environment.GetEnvironmentVariable(ImageVariable) is { Length: > 0 } image ? image : null;

    private static bool Flag(string variable) =>
        bool.TryParse(Environment.GetEnvironmentVariable(variable), out bool value) && value;

    private static int Number(string variable, int fallback)
    {
        string? value = Environment.GetEnvironmentVariable(variable);

        return string.IsNullOrWhiteSpace(value) ? fallback : int.Parse(value, CultureInfo.InvariantCulture);
    }
}
