using FinanceTracker.Infrastructure.Common.Accounts;

namespace FinanceTracker.Ai.Tools;

/// <summary>
/// The tags, accounts and banks a tool was asked for, once checked.
/// </summary>
/// <param name="Tags">The tags by the user's own names for them, null for all.</param>
/// <param name="Accounts">The accounts, those with the banks asked for included, null for all.</param>
/// <param name="Refusal">Why they can't be used, null when they can.</param>
public sealed record CheckedFilters(List<string>? Tags, List<AccountInfo>? Accounts, ToolRefusal? Refusal)
{
    /// <summary>
    /// The accounts' ids, null for all.
    /// </summary>
    public List<Guid>? AccountIds => Accounts?.ConvertAll(static x => x.Id);

    /// <summary>
    /// The accounts in words, null for all.
    /// </summary>
    public List<string>? AccountNames => Accounts?.ConvertAll(AccountLabel.For);
}
