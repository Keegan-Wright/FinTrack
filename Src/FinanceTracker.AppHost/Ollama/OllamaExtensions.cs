using System.Globalization;
using System.Text;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Dotnet;
using Microsoft.Extensions.Configuration;

namespace FinanceTracker.AppHost.Ollama;

/// <summary>
/// Runs Ollama beside FinTrack for the AI module, only in the AI build.
/// </summary>
internal static class OllamaExtensions
{
    /// <summary>
    /// The models pulled on first start when <c>Ollama:Model</c> doesn't say, the two the docs recommend.
    /// </summary>
    private const string DefaultModels = "qwen3.5:9b,qwen3.5:4b";

    /// <summary>
    /// The tokens a model reads at once when <c>Ollama:ContextLength</c> doesn't say. Ollama's own default is too
    /// small for the tools' descriptions, and cuts the start of the prompt, tools included.
    /// </summary>
    private const int DefaultContextLength = 16384;

    extension(IResourceBuilder<DotnetProjectResource> finTrack)
    {
        /// <summary>
        /// An Ollama container with its models kept in a volume, on this machine's GPU when it has one, see
        /// <see cref="OllamaGpu"/>, and FinTrack pointed at it through <c>OLLAMA_ENDPOINT</c>. With
        /// <c>Ollama:Endpoint</c> set, FinTrack uses that server instead and no container starts, e.g. Ollama installed
        /// on Windows or a Mac, where it can use the GPU the container can't. Left out when publishing, a deployment
        /// brings its own, or when <c>Ollama:Enabled</c> is false, e.g. for the tests, which leaves the chat off. <c>Ollama:Port</c> fixes its
        /// port, so other tools on this machine, e.g. a chat app, can reach it between runs. <c>Ollama:Model</c>
        /// names the models to pull, separated by commas. <c>Ollama:ContextLength</c> sets how much a model reads at
        /// once, for FinTrack and every other client.
        /// </summary>
        /// <param name="builder">The app's builder.</param>
        public IResourceBuilder<DotnetProjectResource> WithOllama(IDistributedApplicationBuilder builder)
        {
            if (!builder.ExecutionContext.IsRunMode)
            {
                return finTrack;
            }

            // The AI module's settings, see AiSettings. AI clients don't need Ollama
            finTrack.WithEnvironment("AI_ENABLED", "true").WithEnvironment("MCP_ENABLED", "true");
            if (!builder.Configuration.GetValue("Ollama:Enabled", true))
            {
                return finTrack;
            }

            finTrack.WithEnvironment("CHAT_ENABLED", "true");

            // The AI module's settings, see OllamaSettings
            int contextLength = builder.Configuration.GetValue("Ollama:ContextLength", DefaultContextLength);
            string contextTokens = contextLength.ToString(CultureInfo.InvariantCulture);
            finTrack.WithEnvironment("OLLAMA_CONTEXT_LENGTH", contextTokens);

            string? existing = builder.Configuration["Ollama:Endpoint"];
            if (!string.IsNullOrWhiteSpace(existing))
            {
                return finTrack.WithEnvironment("OLLAMA_ENDPOINT", existing);
            }

            int? port = builder.Configuration.GetValue<int?>("Ollama:Port");
            IResourceBuilder<OllamaResource> ollama = builder.AddOllama("ollama", port)
                .WithDataVolume()
                .WithEnvironment("OLLAMA_CONTEXT_LENGTH", contextTokens);
            if (OllamaGpu.Choose(builder.Configuration["Ollama:Gpu"]) is { } gpu)
            {
                ollama.WithGPUSupport(gpu);
            }

            string models = builder.Configuration["Ollama:Model"] ?? DefaultModels;
            foreach (string model in models.Split(',',
                         StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                ollama.AddModel(ResourceNameFor(model), model);
            }

            return finTrack.WithEnvironment("OLLAMA_ENDPOINT", ollama.GetEndpoint("http"));
        }
    }

    /// <summary>
    /// The model's resource name, its tag included, e.g. <c>ollama-qwen3-5-9b</c> for <c>qwen3.5:9b</c>. The toolkit's
    /// own name leaves the tag out, so two sizes of one model would clash.
    /// </summary>
    /// <remarks>
    /// Aspire takes letters, digits and single hyphens, so anything else becomes one hyphen.
    /// </remarks>
    /// <param name="model">The model, as Ollama names it.</param>
    private static string ResourceNameFor(string model)
    {
        StringBuilder name = new("ollama-");
        foreach (char character in model)
        {
            if (char.IsAsciiLetterOrDigit(character))
            {
                name.Append(char.ToLowerInvariant(character));
            }
            else if (name[^1] != '-')
            {
                name.Append('-');
            }
        }

        return name.ToString().TrimEnd('-');
    }
}
