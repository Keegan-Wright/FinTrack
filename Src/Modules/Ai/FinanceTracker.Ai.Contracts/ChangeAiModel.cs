namespace FinanceTracker.Ai.Contracts;

/// <summary>
/// Chooses the model the signed in user's questions go to.
/// </summary>
public sealed class ChangeAiModel
{
    /// <summary>
    /// The model's name, null for the install's default.
    /// </summary>
    public string? Name { get; set; }
}
