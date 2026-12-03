namespace FinanceTracker.Benchmarks;

/// <summary>
/// Hands the seeded database to the benchmarks. BenchmarkDotNet runs each class in a process of its own.
/// </summary>
public static class BenchmarkEnvironment
{
    private const string ConnectionVariable = "FINTRACK_BENCH_CONNECTION";

    private const string UserVariable = "FINTRACK_BENCH_USER";

    /// <summary>
    /// Shares <paramref name="database"/> with the processes started after this.
    /// </summary>
    public static void Share(BenchmarkDatabase database)
    {
        Environment.SetEnvironmentVariable(ConnectionVariable, database.ConnectionString);
        Environment.SetEnvironmentVariable(UserVariable, database.UserId.ToString());
    }

    /// <summary>
    /// The seeded database's connection string.
    /// </summary>
    public static string ConnectionString => Read(ConnectionVariable);

    /// <summary>
    /// The made up user's id.
    /// </summary>
    public static Guid UserId => Guid.Parse(Read(UserVariable));

    private static string Read(string variable) =>
        Environment.GetEnvironmentVariable(variable) is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException(
                $"{variable} isn't set. Run the benchmarks through the project, which starts and seeds the database.");
}
