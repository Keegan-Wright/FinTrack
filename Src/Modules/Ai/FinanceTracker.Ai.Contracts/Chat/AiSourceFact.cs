namespace FinanceTracker.Ai.Contracts.Chat;

/// <summary>
/// One value a model was given.
/// </summary>
/// <param name="Label">What it is, e.g. <c>Money out</c>.</param>
/// <param name="Value">The value.</param>
public sealed record AiSourceFact(string Label, string Value);
