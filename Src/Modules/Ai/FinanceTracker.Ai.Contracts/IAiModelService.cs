namespace FinanceTracker.Ai.Contracts;

/// <summary>
/// The models the signed in user can choose. The server's works on the database and the AI server, the browser's
/// calls the server.
/// </summary>
public interface IAiModelService
{
    /// <summary>
    /// The models the user can choose, and the one they use.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<AiModels> GetModelsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Chooses the model the user's questions go to.
    /// </summary>
    /// <param name="change">The model.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<AiModels> ChangeModelAsync(ChangeAiModel change, CancellationToken cancellationToken);
}
