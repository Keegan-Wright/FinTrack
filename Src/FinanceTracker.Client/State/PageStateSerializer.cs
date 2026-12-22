using System.Buffers;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.AspNetCore.Components;

namespace FinanceTracker.Client.State;

/// <summary>
/// Writes a page's <c>[PersistentState]</c> values on the server and reads them back in the browser, with the code
/// <see cref="PageStateJsonContext"/> generates rather than reflection, which is slow to start in WebAssembly.
/// </summary>
/// <typeparam name="T">The value's type.</typeparam>
public sealed class PageStateSerializer<T> : PersistentComponentStateSerializer<T>
{
    /// <summary>
    /// How <typeparamref name="T"/> is read and written.
    /// </summary>
    private static readonly JsonTypeInfo<T> TypeInfo = PageStateJson.Options.GetTypeInfo<T>();

    /// <inheritdoc/>
    public override void Persist(T value, IBufferWriter<byte> writer)
    {
        using Utf8JsonWriter json = new(writer);
        JsonSerializer.Serialize(json, value, TypeInfo);
    }

    /// <inheritdoc/>
    public override T Restore(ReadOnlySequence<byte> data)
    {
        Utf8JsonReader json = new(data);

        return JsonSerializer.Deserialize(ref json, TypeInfo)!;
    }
}
