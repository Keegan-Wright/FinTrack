using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace FinanceTracker.Contracts.Api;

/// <summary>
/// The JSON settings both ends of the API use, the web defaults with the code <see cref="ApiJsonContext"/> generates.
/// </summary>
public static class ApiJson
{
    /// <summary>
    /// The API's JSON settings, for the browser's calls.
    /// </summary>
    public static JsonSerializerOptions Options { get; } = CreateOptions();

    /// <summary>
    /// Puts the generated code first in <paramref name="options"/>
    /// </summary>
    /// <param name="options">The settings to add it to.</param>
    public static void AddGenerated(JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.TypeInfoResolverChain.Insert(0, ApiJsonContext.Default);
    }

    private static JsonSerializerOptions CreateOptions()
    {
        JsonSerializerOptions options = new(JsonSerializerDefaults.Web);
        AddGenerated(options);
        options.TypeInfoResolverChain.Add(new DefaultJsonTypeInfoResolver());
        options.MakeReadOnly();

        return options;
    }
}
