using System.ComponentModel;

namespace FinanceTracker.Contracts.Forecasting;

/// <summary>
/// An account the forecast follows.
/// </summary>
public class ForecastAccount
{
    /// <summary>
    /// The account's id.
    /// </summary>
    [Description("The account's id")]
    public Guid AccountId { get; init; }

    /// <summary>
    /// What the account is called.
    /// </summary>
    [Description("Name of the account")]
    public required string Name { get; init; }

    /// <summary>
    /// Whether it's a savings account, which safe to spend leaves out.
    /// </summary>
    [Description("Whether it's a savings account, left out of safe to spend")]
    public bool IsSavings { get; init; }
}
