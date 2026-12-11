namespace FinanceTracker.Client.Components.Search;

/// <summary>
/// One row of search's list, which the arrows move through and Enter opens.
/// </summary>
/// <param name="Group">The heading it's under, e.g. <c>Pages</c>.</param>
/// <param name="Title">What it says.</param>
/// <param name="Detail">What it is or where it's from, e.g. <c>Budget</c>, null for nothing.</param>
/// <param name="Icon">Its icon.</param>
/// <param name="Open">What choosing it does.</param>
/// <param name="Amount">A transaction's amount, null for other rows.</param>
public sealed record SearchOption(
    string Group,
    string Title,
    string? Detail,
    string Icon,
    Func<Task> Open,
    decimal? Amount = null);
