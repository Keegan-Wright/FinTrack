namespace FinanceTracker.Ai.Providers;

/// <summary>
/// What a model can do.
/// </summary>
/// <param name="Tools">Whether it can call tools.</param>
/// <param name="Thinking">Whether it can think before it answers.</param>
public sealed record AiModelAbilities(bool Tools, bool Thinking)
{
    /// <summary>
    /// What a model the provider doesn't have can do.
    /// </summary>
    public static AiModelAbilities None { get; } = new(Tools: false, Thinking: false);
}
