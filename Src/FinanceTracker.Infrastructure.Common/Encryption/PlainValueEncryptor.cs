using System.Data.Common;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;

namespace FinanceTracker.Infrastructure.Common.Encryption;

/// <summary>
/// Encrypts values still stored in plain text, left by a column that was plain before it was marked encrypted. They're
/// encrypted in place, as they are, so they read back the same. EF can't load a row holding one, so this works on the
/// table's raw values, before <see cref="ContextEncryptionKeyRotator{TContext}"/> loads the rows to tag them.
/// </summary>
/// <remarks>
/// A value counts as encrypted when it has the encrypted format, a key id and Base64. Anything else that isn't empty
/// is plain. In JSON that includes values that aren't strings, e.g. a flag stored as <c>true</c>.
/// <para>
/// It's how a column that already holds values is encrypted. Mark the property encrypted, and in the migration turn
/// the column into text and clear the table's integrity tags. The next start encrypts the values and tags the rows.
/// </para>
/// </remarks>
internal static partial class PlainValueEncryptor
{
    /// <summary>
    /// Encrypts the plain values in <paramref name="entityType"/>'s table, in its columns and in its complex types
    /// stored as JSON.
    /// </summary>
    /// <param name="context">The context whose table it is.</param>
    /// <param name="encryptionService">Encrypts the values.</param>
    /// <param name="entityType">The entity.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>How many rows had a plain value.</returns>
    public static async Task<int> EncryptAsync(DbContext context, IColumnEncryptionService encryptionService,
        IEntityType entityType, CancellationToken cancellationToken)
    {
        StoreObjectIdentifier table = StoreObjectIdentifier.Table(entityType.GetTableName()!, entityType.GetSchema());

        List<string> keyColumns = entityType.FindPrimaryKey()!.Properties
            .Select(x => x.GetColumnName(table)!)
            .ToList();

        List<string> columns = EncryptedColumns(entityType, table).Distinct().ToList();

        List<IComplexProperty> jsonProperties = RowIntegrity.CoveredComplex(entityType)
            .Where(static x => x.ComplexType.IsMappedToJson())
            .ToList();

        if (columns.Count == 0 && jsonProperties.Count == 0)
        {
            return 0;
        }

        List<PlainRow> rows = await ReadRowsAsync(context, entityType, keyColumns, columns, jsonProperties,
            cancellationToken);

        List<PlainRow> changed = rows
            .Where(row => EncryptRow(row, columns, jsonProperties, encryptionService))
            .ToList();

        if (changed.Count == 0)
        {
            return 0;
        }

        await WriteRowsAsync(context, entityType, keyColumns, changed, cancellationToken);

        return changed.Count;
    }

    /// <summary>
    /// The columns of <paramref name="type"/>'s encrypted values, its own and those of its complex types stored in its
    /// columns, at any depth.
    /// </summary>
    /// <param name="type">The entity or complex type.</param>
    /// <param name="table">The table.</param>
    private static IEnumerable<string> EncryptedColumns(ITypeBase type, StoreObjectIdentifier table)
    {
        IEnumerable<string> own = type.GetDeclaredProperties()
            .Where(RowIntegrity.IsEncrypted)
            .Select(x => x.GetColumnName(table)!);

        IEnumerable<string> complex = RowIntegrity.CoveredComplex(type)
            .Where(static x => !x.ComplexType.IsMappedToJson())
            .SelectMany(x => EncryptedColumns(x.ComplexType, table));

        return own.Concat(complex);
    }

    /// <summary>
    /// Every row's key and raw encrypted values, the JSON as text.
    /// </summary>
    /// <param name="context">The context whose table it is.</param>
    /// <param name="entityType">The entity.</param>
    /// <param name="keyColumns">The key's columns.</param>
    /// <param name="columns">The encrypted columns.</param>
    /// <param name="jsonProperties">The complex types stored as JSON.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<List<PlainRow>> ReadRowsAsync(DbContext context, IEntityType entityType,
        List<string> keyColumns, List<string> columns, List<IComplexProperty> jsonProperties,
        CancellationToken cancellationToken)
    {
        IEnumerable<string> selected = keyColumns.Select(Quoted)
            .Concat(columns.Select(Quoted))
            .Concat(jsonProperties.Select(static x =>
                $"CAST({Quoted(x.ComplexType.GetContainerColumnName()!)} AS TEXT)"));

        DbConnection connection = context.Database.GetDbConnection();
        await context.Database.OpenConnectionAsync(cancellationToken);
        await using DbCommand command = connection.CreateCommand();

        command.CommandText = $"SELECT {string.Join(", ", selected)} FROM {QuotedTable(entityType)}";
        command.Transaction = context.Database.CurrentTransaction?.GetDbTransaction();

        List<PlainRow> rows = [];
        await using DbDataReader reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            object[] key = keyColumns.Select((_, i) => reader.GetValue(i)).ToArray();
            int valuesFrom = keyColumns.Count;
            string?[] values = columns.Select((_, i) => TextOrNull(reader, valuesFrom + i)).ToArray();
            int jsonFrom = valuesFrom + columns.Count;
            string?[] json = jsonProperties.Select((_, i) => TextOrNull(reader, jsonFrom + i)).ToArray();
            rows.Add(new PlainRow(key, values, json));
        }

        return rows;
    }

    /// <summary>
    /// Encrypts the row's plain values in place.
    /// </summary>
    /// <param name="row">The row.</param>
    /// <param name="columns">The encrypted columns, in the order of its values.</param>
    /// <param name="jsonProperties">The complex types stored as JSON, in the order of its JSON.</param>
    /// <param name="encryptionService">Encrypts the values.</param>
    /// <returns>Whether any value was plain.</returns>
    private static bool EncryptRow(PlainRow row, List<string> columns, List<IComplexProperty> jsonProperties,
        IColumnEncryptionService encryptionService)
    {
        for (int i = 0; i < columns.Count; i++)
        {
            if (IsPlain(row.Values[i]))
            {
                row.Changed.Add(new PlainRowChange(columns[i], null, encryptionService.Encrypt(row.Values[i])));
            }
        }

        for (int i = 0; i < jsonProperties.Count; i++)
        {
            if (row.Json[i] is null)
            {
                continue;
            }

            JsonNode? node = JsonNode.Parse(row.Json[i]!);

            if (EncryptJson(node, jsonProperties[i], encryptionService))
            {
                IComplexType complexType = jsonProperties[i].ComplexType;

                row.Changed.Add(new PlainRowChange(complexType.GetContainerColumnName()!,
                    complexType.GetContainerColumnType(), node!.ToJsonString()));
            }
        }

        return row.Changed.Count > 0;
    }

    /// <summary>
    /// Encrypts the plain values in a complex value stored as JSON, one item or a list of them.
    /// </summary>
    /// <param name="node">The JSON.</param>
    /// <param name="complexProperty">The complex property it's the value of.</param>
    /// <param name="encryptionService">Encrypts the values.</param>
    /// <returns>Whether any value was plain.</returns>
    private static bool EncryptJson(JsonNode? node, IComplexProperty complexProperty,
        IColumnEncryptionService encryptionService)
    {
        if (node is JsonArray items)
        {
            bool changed = false;

            foreach (JsonNode? item in items)
            {
                changed |= EncryptJsonObject(item as JsonObject, complexProperty.ComplexType, encryptionService);
            }

            return changed;
        }

        return EncryptJsonObject(node as JsonObject, complexProperty.ComplexType, encryptionService);
    }

    /// <summary>
    /// Encrypts the plain values in one JSON object, and in the complex values it holds.
    /// </summary>
    /// <param name="item">The object, null when there isn't one.</param>
    /// <param name="complexType">Its type.</param>
    /// <param name="encryptionService">Encrypts the values.</param>
    /// <returns>Whether any value was plain.</returns>
    private static bool EncryptJsonObject(JsonObject? item, IComplexType complexType,
        IColumnEncryptionService encryptionService)
    {
        if (item is null)
        {
            return false;
        }

        bool changed = false;

        foreach (IProperty property in complexType.GetProperties().Where(RowIntegrity.IsEncrypted))
        {
            string name = property.GetJsonPropertyName() ?? property.Name;

            if (item[name] is JsonValue value && IsPlain(RawText(value)))
            {
                item[name] = encryptionService.Encrypt(RawText(value));
                changed = true;
            }
        }

        foreach (IComplexProperty nested in RowIntegrity.CoveredComplex(complexType))
        {
            string name = nested.ComplexType.GetJsonPropertyName() ?? nested.Name;
            changed |= EncryptJson(item[name], nested, encryptionService);
        }

        return changed;
    }

    /// <summary>
    /// Writes the rows' encrypted values back, in one transaction.
    /// </summary>
    /// <param name="context">The context whose table it is.</param>
    /// <param name="entityType">The entity.</param>
    /// <param name="keyColumns">The key's columns.</param>
    /// <param name="rows">The rows that had a plain value.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task WriteRowsAsync(DbContext context, IEntityType entityType, List<string> keyColumns,
        List<PlainRow> rows, CancellationToken cancellationToken)
    {
        DbConnection connection = context.Database.GetDbConnection();
        await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        foreach (PlainRow row in rows)
        {
            await using DbCommand command = connection.CreateCommand();
            command.Transaction = transaction.GetDbTransaction();

            // A JSON column with its own type, e.g. Postgres' jsonb, is given its new value as that type
            List<string> sets = [];

            foreach (PlainRowChange change in row.Changed)
            {
                string parameter = AddParameter(command, change.Value);

                sets.Add(change.ColumnType is null
                    ? $"{Quoted(change.Column)} = {parameter}"
                    : $"{Quoted(change.Column)} = CAST({parameter} AS {change.ColumnType})");
            }

            IEnumerable<string> where = keyColumns.Select((column, i) =>
                $"{Quoted(column)} = {AddParameter(command, row.Key[i])}");

            command.CommandText =
                $"UPDATE {QuotedTable(entityType)} SET {string.Join(", ", sets)} WHERE {string.Join(" AND ", where)}";

            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>
    /// Adds a parameter to the command, returning its name.
    /// </summary>
    /// <param name="command">The command.</param>
    /// <param name="value">The parameter's value.</param>
    private static string AddParameter(DbCommand command, object? value)
    {
        DbParameter parameter = command.CreateParameter();
        parameter.ParameterName = $"@p{command.Parameters.Count}";
        parameter.Value = value ?? DBNull.Value;
        command.Parameters.Add(parameter);

        return parameter.ParameterName;
    }

    /// <summary>
    /// Whether <paramref name="value"/> is a plain value rather than an encrypted one or nothing.
    /// </summary>
    /// <param name="value">The value as stored.</param>
    private static bool IsPlain(string? value) => !string.IsNullOrEmpty(value) && !EncryptedFormat().IsMatch(value);

    /// <summary>
    /// A JSON value as text, a string as it is and anything else, e.g. <c>true</c>, as JSON writes it.
    /// </summary>
    /// <param name="value">The value.</param>
    private static string RawText(JsonValue value) =>
        value.GetValueKind() == JsonValueKind.String ? value.GetValue<string>() : value.ToJsonString();

    /// <summary>
    /// A column's value as text, null when it's null.
    /// </summary>
    /// <param name="reader">The reader on the row.</param>
    /// <param name="ordinal">The column's position.</param>
    private static string? TextOrNull(DbDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : Convert.ToString(reader.GetValue(ordinal), CultureInfo.InvariantCulture);

    /// <summary>
    /// An identifier, quoted.
    /// </summary>
    /// <param name="name">The identifier.</param>
    private static string Quoted(string name) => $"\"{name}\"";

    /// <summary>
    /// <paramref name="entityType"/>'s table, quoted, with its schema when it has one.
    /// </summary>
    /// <param name="entityType">The entity.</param>
    private static string QuotedTable(IEntityType entityType) =>
        entityType.GetSchema() is { } schema
            ? $"{Quoted(schema)}.{Quoted(entityType.GetTableName()!)}"
            : Quoted(entityType.GetTableName()!);

    /// <summary>
    /// What <see cref="ColumnEncryptionService"/> writes, a key id, a colon and Base64.
    /// </summary>
    [GeneratedRegex("^[0-9]+:[A-Za-z0-9+/]+={0,2}$")]
    private static partial Regex EncryptedFormat();
}
