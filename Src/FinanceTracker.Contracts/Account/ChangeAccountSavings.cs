using System.ComponentModel;

namespace FinanceTracker.Contracts.Account;

/// <summary>
/// Whether an account counts as a savings account, for the savings rate and runway.
/// </summary>
public class ChangeAccountSavings
{
    /// <summary>
    /// Whether it's a savings account.
    /// </summary>
    [Description("Whether it's a savings account")]
    public required bool IsSavings { get; init; }
}
