using BenchmarkDotNet.Attributes;
using FinanceTracker.Infrastructure.Common.Encryption;
using FinanceTracker.Tests.Unit.Shared;

namespace FinanceTracker.Benchmarks;

/// <summary>
/// One encrypted column's value, read and written.
/// </summary>
public class DecryptionBenchmarks
{
    private readonly ColumnEncryptionService _encryption = new(TestEncryptionKeys.Keyring());

    private string _description = null!;

    private string _amount = null!;

    /// <summary>
    /// Encrypts the values the benchmarks read.
    /// </summary>
    [GlobalSetup]
    public void EncryptValues()
    {
        _description = _encryption.Encrypt("Corner Grocer 123");
        _amount = _encryption.Encrypt(-42.18m);
    }

    /// <summary>
    /// A transaction's description.
    /// </summary>
    [Benchmark(Baseline = true)]
    public string? DecryptText() => _encryption.Decrypt<string>(_description);

    /// <summary>
    /// A transaction's amount.
    /// </summary>
    [Benchmark]
    public decimal DecryptAmount() => _encryption.Decrypt<decimal>(_amount);

    /// <summary>
    /// A description, as each new transaction is saved.
    /// </summary>
    [Benchmark]
    public string EncryptText() => _encryption.Encrypt("Corner Grocer 123");

    /// <summary>
    /// A blind index, as matched values are saved and searched by.
    /// </summary>
    [Benchmark]
    public string BlindIndex() => _encryption.ComputeBlindIndex("Corner Grocer 123");
}
