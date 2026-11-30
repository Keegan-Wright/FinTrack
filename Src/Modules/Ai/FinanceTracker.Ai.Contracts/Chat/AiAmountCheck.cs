namespace FinanceTracker.Ai.Contracts.Chat;

/// <summary>
/// Whether an amount in an answer is in the data the model was given.
/// </summary>
/// <param name="Amount">The amount as the answer has it, e.g. <c>£58.82</c>.</param>
/// <param name="FoundIn">The source it's in, e.g. <c>Totals</c>, null when it isn't in any.</param>
public sealed record AiAmountCheck(string Amount, string? FoundIn);
