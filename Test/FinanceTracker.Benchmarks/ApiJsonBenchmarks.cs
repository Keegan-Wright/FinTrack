using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using BenchmarkDotNet.Attributes;
using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Benchmarks;

/// <summary>
/// The whole history as the API's JSON.
/// </summary>
public class ApiJsonBenchmarks
{
    private static readonly JsonSerializerOptions Reflection = new(JsonSerializerDefaults.Web)
    {
        TypeInfoResolver = new DefaultJsonTypeInfoResolver()
    };

    private List<Transaction> _transactions = null!;

    private byte[] _json = null!;

    /// <summary>
    /// Reads the whole history once, and its JSON.
    /// </summary>
    [GlobalSetup]
    public async Task LoadTransactionsAsync()
    {
        BenchmarkServices services = BenchmarkServices.FromEnvironment();

        _transactions = await services.Transactions
            .GetAllTransactionsAsync(new FilterTransactions(), CancellationToken.None).ToListAsync();

        _json = JsonSerializer.SerializeToUtf8Bytes(_transactions, ApiJson.Options);
    }

    /// <summary>
    /// Written with the generated code, as the server does.
    /// </summary>
    [Benchmark(Baseline = true)]
    public Task WriteGenerated() => JsonSerializer.SerializeAsync(Stream.Null, _transactions, ApiJson.Options);

    /// <summary>
    /// Written by reflection.
    /// </summary>
    [Benchmark]
    public Task WriteReflection() => JsonSerializer.SerializeAsync(Stream.Null, _transactions, Reflection);

    /// <summary>
    /// Read with the generated code, as the browser does.
    /// </summary>
    [Benchmark]
    public List<Transaction>? ReadGenerated() => JsonSerializer.Deserialize<List<Transaction>>(_json, ApiJson.Options);

    /// <summary>
    /// Read by reflection.
    /// </summary>
    [Benchmark]
    public List<Transaction>? ReadReflection() => JsonSerializer.Deserialize<List<Transaction>>(_json, Reflection);
}
