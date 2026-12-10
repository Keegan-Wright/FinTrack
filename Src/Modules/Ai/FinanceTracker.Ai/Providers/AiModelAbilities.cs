namespace FinanceTracker.Ai.Providers;

/// <summary>
/// What a model can do.
/// </summary>
/// <param name="Tools">Whether it can call tools.</param>
/// <param name="Thinking">Whether it can be told to think before it answers, or not to.</param>
/// <param name="Vision">Whether it can see images, e.g. to read a receipt.</param>
public sealed record AiModelAbilities(bool Tools, bool Thinking, bool Vision = false)
{
    /// <summary>
    /// What a model the provider doesn't have can do.
    /// </summary>
    public static AiModelAbilities None { get; } = new(Tools: false, Thinking: false, Vision: false);
}
