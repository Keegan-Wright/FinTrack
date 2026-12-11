namespace FinanceTracker.Infrastructure.Common.Encryption;

/// <summary>
/// A row read by <see cref="PlainValueEncryptor"/>, its key and raw encrypted values, and what's to be written back.
/// </summary>
/// <param name="Key">The key's values, in the order of its columns.</param>
/// <param name="Values">The encrypted columns' values as stored, null for none.</param>
/// <param name="Json">The complex types stored as JSON, as text, null for none.</param>
internal sealed record PlainRow(object[] Key, string?[] Values, string?[] Json)
{
    /// <summary>
    /// The columns whose plain values were encrypted, with what to write.
    /// </summary>
    public List<PlainRowChange> Changed { get; } = [];
}
