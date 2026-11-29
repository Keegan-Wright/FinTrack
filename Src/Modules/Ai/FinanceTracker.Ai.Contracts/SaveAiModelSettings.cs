namespace FinanceTracker.Ai.Contracts;

/// <summary>
/// Which models users may use.
/// </summary>
public sealed class SaveAiModelSettings
{
    /// <summary>
    /// The names of the models users may use.
    /// </summary>
    public IReadOnlyList<string> Allowed { get; set; } = [];

    /// <summary>
    /// The one used by anyone who hasn't chosen one, among <see cref="Allowed"/>. Null only when none are allowed.
    /// </summary>
    public string? Default { get; set; }
}
