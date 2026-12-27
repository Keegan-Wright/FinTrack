using System.ComponentModel;

namespace FinanceTracker.Contracts.OtherApps;

/// <summary>
/// What another app's export holds and what bringing it over would do, before anything is saved.
/// </summary>
public class AppImportPreview
{
    /// <summary>
    /// The most transactions left out that are listed.
    /// </summary>
    public const int MaxLeftOut = 50;

    /// <summary>
    /// Which app it's from.
    /// </summary>
    [Description("Which app it's from")]
    public OtherApp App { get; init; }

    /// <summary>
    /// Its accounts, in the order <see cref="AppImportOptions.AccountIds"/> follows.
    /// </summary>
    [Description("Its accounts")]
    public List<AppImportAccount> Accounts { get; init; } = [];

    /// <summary>
    /// The tags that would be made, from its categories and tags.
    /// </summary>
    [Description("The tags that would be made")]
    public List<string> NewTags { get; init; } = [];

    /// <summary>
    /// The budgets that would come over.
    /// </summary>
    [Description("The budgets that would come over")]
    public List<AppImportBudget> Budgets { get; init; } = [];

    /// <summary>
    /// The budgets that can't.
    /// </summary>
    [Description("The budgets that can't come over, and why")]
    public List<AppLeftOut> BudgetsLeftOut { get; init; } = [];

    /// <summary>
    /// The rules that would come over.
    /// </summary>
    [Description("The rules that would come over")]
    public List<AppImportRule> Rules { get; init; } = [];

    /// <summary>
    /// The rules that can't.
    /// </summary>
    [Description("The rules that can't come over, and why")]
    public List<AppLeftOut> RulesLeftOut { get; init; } = [];

    /// <summary>
    /// The transactions left out, e.g. starting balances or rows that can't be read.
    /// </summary>
    [Description("The transactions left out, and why")]
    public List<AppLeftOut> TransactionsLeftOut { get; init; } = [];

    /// <summary>
    /// How many are left out, when there are more than <see cref="MaxLeftOut"/> to list.
    /// </summary>
    [Description("How many transactions or groups of them are left out, more than are listed when there are many")]
    public int TransactionsLeftOutCount { get; init; }

    /// <summary>
    /// How its days are written, null when it doesn't need saying.
    /// </summary>
    [Description("How its days are written, null when it doesn't need saying")]
    public string? DateFormat { get; init; }

    /// <summary>
    /// The ways that read every day in it, for the user to choose from.
    /// </summary>
    [Description("The ways its days could be written")]
    public List<string> DateFormats { get; init; } = [];
}
