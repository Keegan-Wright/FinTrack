namespace FinanceTracker.Ai.Contracts;

/// <summary>
/// A model the user can choose.
/// </summary>
public sealed class AiModel
{
    /// <summary>
    /// The model's name, e.g. <c>qwen3:8b</c>.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// How many parameters it has, e.g. <c>8.2B</c>, null when its provider doesn't say.
    /// </summary>
    public string? ParameterSize { get; init; }

    /// <summary>
    /// Whether it can be told to think before it answers, or not to.
    /// </summary>
    public bool CanThink { get; init; }

    /// <summary>
    /// Whether it can see images, so it can read the text of receipts that are photos.
    /// </summary>
    public bool CanSeeImages { get; init; }
}
