using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using FinanceTracker.Contracts.Api;

namespace FinanceTracker.Client.State;

/// <summary>
/// The JSON settings for what pages hand from the prerender to the browser, see <see cref="PageStateSerializer{T}"/>.
/// </summary>
public static class PageStateJson
{
    /// <summary>
    /// The web defaults with the generated code, <see cref="PageStateJsonContext"/> then the API's. A type in neither
    /// still works, through reflection, only slower.
    /// </summary>
    public static JsonSerializerOptions Options { get; } = CreateOptions();

    private static JsonSerializerOptions CreateOptions()
    {
        JsonSerializerOptions options = new(JsonSerializerDefaults.Web);
        options.TypeInfoResolverChain.Add(PageStateJsonContext.Default);
        options.TypeInfoResolverChain.Add(ApiJsonContext.Default);
        options.TypeInfoResolverChain.Add(new DefaultJsonTypeInfoResolver());
        options.MakeReadOnly();

        return options;
    }
}
