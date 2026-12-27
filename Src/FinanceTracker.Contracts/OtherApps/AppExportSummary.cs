using System.ComponentModel;

namespace FinanceTracker.Contracts.OtherApps;

/// <summary>
/// What a file for another app would hold, and what can't go in it.
/// </summary>
public class AppExportSummary
{
    /// <summary>
    /// The app it's for.
    /// </summary>
    [Description("The app it's for")]
    public OtherApp App { get; init; }

    /// <summary>
    /// How many accounts and cards.
    /// </summary>
    [Description("How many accounts and cards")]
    public int AccountCount { get; init; }

    /// <summary>
    /// How many transactions.
    /// </summary>
    [Description("How many transactions")]
    public int TransactionCount { get; init; }

    /// <summary>
    /// How many budgets.
    /// </summary>
    [Description("How many budgets")]
    public int BudgetCount { get; init; }

    /// <summary>
    /// How many rules.
    /// </summary>
    [Description("How many rules")]
    public int RuleCount { get; init; }

    /// <summary>
    /// The budgets and rules that can't go, and why.
    /// </summary>
    [Description("The budgets and rules that can't go, and why")]
    public List<AppLeftOut> LeftOut { get; init; } = [];

    /// <summary>
    /// The rules that go without part of what they do.
    /// </summary>
    [Description("The rules that go without part of what they do")]
    public List<AppImportRule> PartRules { get; init; } = [];
}
