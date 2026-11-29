namespace FinanceTracker.Ai.Contracts;

/// <summary>
/// Which models users may use, for admins. The server's works on the database and the AI server, the browser's calls
/// the server.
/// </summary>
public interface IAiModelSettingsService
{
    /// <summary>
    /// The models on the AI server and which of them users may use.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<AiModelSettings> GetSettingsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Saves which models users may use.
    /// </summary>
    /// <param name="settings">The models allowed and the default.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<AiModelSettings> SaveSettingsAsync(SaveAiModelSettings settings, CancellationToken cancellationToken);
}
