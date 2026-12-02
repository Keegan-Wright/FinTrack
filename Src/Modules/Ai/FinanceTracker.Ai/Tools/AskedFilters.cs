namespace FinanceTracker.Ai.Tools;

/// <summary>
/// The tags, accounts and banks a tool was asked for, not yet checked.
/// </summary>
/// <param name="Tags">The tags, null or empty for all.</param>
/// <param name="AccountIds">The accounts, null or empty for all.</param>
/// <param name="Banks">The banks, null or empty for all.</param>
public sealed record AskedFilters(List<string>? Tags, List<Guid>? AccountIds, List<string>? Banks);
