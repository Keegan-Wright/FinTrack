using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Diagnosers;
using FinanceTracker.Tests.Integration;

namespace FinanceTracker.Benchmarks;

/// <summary>
/// BenchmarkDotNet's defaults, its Markdown, HTML and CSV reports, plus memory per call. Reports go in a folder of
/// their own under the repository's <c>TestResults</c>.
/// </summary>
public static class BenchmarkConfiguration
{
    /// <summary>
    /// The configuration, reporting into a folder named after now.
    /// </summary>
    public static IConfig Create() => DefaultConfig.Instance
        .AddDiagnoser(MemoryDiagnoser.Default)
        .WithArtifactsPath(Path.Combine(RepositoryFolder.Root(), "TestResults",
            $"benchmarks-{DateTime.Now:yyyyMMdd-HHmmss}"));
}
