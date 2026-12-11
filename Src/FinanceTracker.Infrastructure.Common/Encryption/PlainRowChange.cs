namespace FinanceTracker.Infrastructure.Common.Encryption;

/// <summary>
/// A column of a <see cref="PlainRow"/> to write back once its plain values are encrypted.
/// </summary>
/// <param name="Column">The column.</param>
/// <param name="ColumnType">The column's own type to write the value as, e.g. jsonb, null for none.</param>
/// <param name="Value">The value to write.</param>
internal sealed record PlainRowChange(string Column, string? ColumnType, string Value);
