using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FinanceTracker.Ai.Providers.Ollama;

/// <summary>
/// Sets up the install's Ollama server.
/// </summary>
internal static class OllamaExtensions
{
    /// <summary>
    /// How long an answer may take to start. The model may have to load into memory first.
    /// </summary>
    private static readonly TimeSpan AnswerTimeout = TimeSpan.FromMinutes(5);

    extension(IServiceCollection services)
    {
        /// <summary>
        /// The Ollama server in <paramref name="configuration"/> as a provider. Its client goes without the service
        /// defaults' retries, which give up on a slow answer and ask the model again.
        /// </summary>
        /// <param name="configuration">The app's settings.</param>
        public IServiceCollection AddOllama(IConfiguration configuration)
        {
            OllamaSettings settings = OllamaSettings.From(configuration);
            services.AddSingleton(settings);
            services.AddSingleton<IAiProvider, OllamaProvider>();

            IHttpClientBuilder client = services.AddHttpClient(OllamaProvider.ClientName, http =>
            {
                http.BaseAddress = settings.Endpoint;
                http.Timeout = AnswerTimeout;
            });

#pragma warning disable EXTEXP0001 // Experimental, but the supported way to take the defaults' handler off one client
            client.RemoveAllResilienceHandlers();
#pragma warning restore EXTEXP0001

            return services;
        }
    }
}
