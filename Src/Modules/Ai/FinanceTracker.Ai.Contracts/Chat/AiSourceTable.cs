namespace FinanceTracker.Ai.Contracts.Chat;

/// <summary>
/// A list a model was given.
/// </summary>
/// <param name="Title">What it's of, e.g. <c>Groups</c>.</param>
/// <param name="Columns">The columns' names.</param>
/// <param name="Rows">The rows, a value for each column.</param>
public sealed record AiSourceTable(string Title, IReadOnlyList<string> Columns,
    IReadOnlyList<IReadOnlyList<string>> Rows);
