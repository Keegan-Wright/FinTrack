using System.ComponentModel;

namespace FinanceTracker.Contracts.Account;

/// <summary>
/// Whether an account is an ISA, for the tax year's ISA allowance and savings interest.
/// </summary>
public class ChangeAccountIsa
{
    /// <summary>
    /// Whether it's an ISA.
    /// </summary>
    [Description("Whether it's an ISA")]
    public required bool IsIsa { get; init; }
}
