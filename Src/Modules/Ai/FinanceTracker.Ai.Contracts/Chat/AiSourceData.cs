namespace FinanceTracker.Ai.Contracts.Chat;

/// <summary>
/// The data a model was given to answer from, for the user to check the answer against.
/// </summary>
/// <param name="Facts">Its single values.</param>
/// <param name="Tables">Its lists.</param>
public sealed record AiSourceData(IReadOnlyList<AiSourceFact> Facts, IReadOnlyList<AiSourceTable> Tables);
