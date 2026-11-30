using System.Globalization;
using Microsoft.Extensions.Configuration;

namespace FinanceTracker.Ai.Providers.Ollama;

/// <summary>
/// The Ollama server everyone's AI runs on, from the environment.
/// </summary>
/// <param name="Endpoint">Its address, null when it isn't set, and AI is off.</param>
/// <param name="ContextLength">How many tokens a model reads at once.</param>
public sealed record OllamaSettings(Uri? Endpoint, int ContextLength)
{
    /// <summary>
    /// The environment variable giving its address.
    /// </summary>
    public const string EndpointVariable = "OLLAMA_ENDPOINT";

    /// <summary>
    /// The environment variable giving how many tokens a model reads at once.
    /// </summary>
    public const string ContextLengthVariable = "OLLAMA_CONTEXT_LENGTH";

    /// <summary>
    /// The tokens a model reads at once when not set. Ollama's own default is too small for the tools' descriptions,
    /// and cuts the start of the prompt, tools included.
    /// </summary>
    public const int DefaultContextLength = 16384;

    /// <summary>
    /// The settings in <paramref name="configuration"/>.
    /// </summary>
    /// <param name="configuration">The app's settings.</param>
    /// <exception cref="InvalidOperationException">One of them can't be used.</exception>
    public static OllamaSettings From(IConfiguration configuration)
    {
        return new OllamaSettings(EndpointFrom(configuration), ContextLengthFrom(configuration));
    }

    /// <summary>
    /// How many tokens a model reads at once.
    /// </summary>
    /// <param name="configuration">The app's settings.</param>
    /// <exception cref="InvalidOperationException">It isn't a whole number above 0.</exception>
    private static int ContextLengthFrom(IConfiguration configuration)
    {
        string? value = configuration[ContextLengthVariable];
        if (string.IsNullOrWhiteSpace(value))
        {
            return DefaultContextLength;
        }

        bool isNumber = int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int contextLength);
        if (!isNumber || contextLength <= 0)
        {
            throw new InvalidOperationException($"{ContextLengthVariable} has to be a whole number above 0.");
        }

        return contextLength;
    }

    /// <summary>
    /// The server's address, ending in a slash so a path in it is kept, null when not set.
    /// </summary>
    /// <param name="configuration">The app's settings.</param>
    /// <exception cref="InvalidOperationException">It isn't an http or https address.</exception>
    private static Uri? EndpointFrom(IConfiguration configuration)
    {
        string? endpoint = configuration[EndpointVariable];
        if (string.IsNullOrWhiteSpace(endpoint))
        {
            return null;
        }

        bool isAddress = Uri.TryCreate($"{endpoint.Trim().TrimEnd('/')}/", UriKind.Absolute, out Uri? address);
        if (!isAddress || (address!.Scheme != Uri.UriSchemeHttp && address.Scheme != Uri.UriSchemeHttps))
        {
            throw new InvalidOperationException(
                $"{EndpointVariable} has to be an http or https address, e.g. http://ollama:11434.");
        }

        return address;
    }
}
