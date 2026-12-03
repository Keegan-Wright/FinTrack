// Benchmarks the server's heaviest calls, decryption, the API's JSON and the chart points against a user with years of
// history, see Docs/development/testing.md. Needs Docker, for a throwaway Postgres seeded once for every benchmark.
//
//   dotnet run -c Release --project Test/FinanceTracker.Benchmarks -- --filter '*'
//
// FINTRACK_PERF_TRANSACTIONS sets the history's size, as for the page benchmark. Anything after -- is BenchmarkDotNet's,
// e.g. --filter '*Budget*' for one class or --job short for a quick look.

using BenchmarkDotNet.Running;
using FinanceTracker.Benchmarks;
using FinanceTracker.Tests.Integration.Performance;

Console.WriteLine($"Starting Postgres and seeding {PerformanceSettings.Transactions:N0} transactions");
await using BenchmarkDatabase database = await BenchmarkDatabase.StartAsync(CancellationToken.None);
BenchmarkEnvironment.Share(database);
BenchmarkSwitcher.FromAssembly(typeof(BenchmarkDatabase).Assembly).Run(args, BenchmarkConfiguration.Create());
