namespace FinanceTracker.Ai.Tools;

/// <summary>
/// The tags and accounts a tool was asked for, once checked.
/// </summary>
/// <param name="Tags">The tags by the user's own names for them, null for all.</param>
/// <param name="Refusal">Why they can't be used, null when they can.</param>
public sealed record CheckedFilters(List<string>? Tags, ToolRefusal? Refusal);
