using FinanceTracker.Contracts.OtherApps;

namespace FinanceTracker.Infrastructure.OtherApps;

/// <summary>
/// What another app holds, or would hold, in one shape whichever app it is. Each app's reader makes one from its
/// export, and FinTrack's own data is made into one for each app's writer.
/// </summary>
internal sealed record AppData
{
    /// <summary>
    /// The app it's from or for.
    /// </summary>
    public required OtherApp App { get; init; }

    /// <summary>
    /// Its accounts, with their transactions.
    /// </summary>
    public List<AppAccount> Accounts { get; init; } = [];

    /// <summary>
    /// Its budgets.
    /// </summary>
    public List<AppBudget> Budgets { get; init; } = [];

    /// <summary>
    /// The budgets that can't move, and why.
    /// </summary>
    public List<AppLeftOut> BudgetsLeftOut { get; init; } = [];

    /// <summary>
    /// Its rules, in the order they run.
    /// </summary>
    public List<AppRule> Rules { get; init; } = [];

    /// <summary>
    /// The rules that can't move, and why.
    /// </summary>
    public List<AppLeftOut> RulesLeftOut { get; init; } = [];

    /// <summary>
    /// The transactions that can't move, and why.
    /// </summary>
    public List<AppLeftOut> TransactionsLeftOut { get; init; } = [];

    /// <summary>
    /// How its days were read, null when it doesn't need saying.
    /// </summary>
    public string? DateFormat { get; init; }

    /// <summary>
    /// The ways that read every day in it.
    /// </summary>
    public List<string> DateFormats { get; init; } = [];
}
