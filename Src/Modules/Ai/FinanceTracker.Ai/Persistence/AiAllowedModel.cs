namespace FinanceTracker.Ai.Persistence;

/// <summary>
/// A model an admin lets users use.
/// </summary>
public class AiAllowedModel
{
    /// <summary>
    /// The longest name.
    /// </summary>
    public const int NameMaxLength = 256;

    /// <summary>
    /// The model's name, e.g. <c>qwen3:8b</c>.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Whether it's the default for anyone who hasn't chosen one.
    /// </summary>
    public bool IsDefault { get; set; }
}
