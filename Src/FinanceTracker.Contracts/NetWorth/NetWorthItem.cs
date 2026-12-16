using System.ComponentModel;

namespace FinanceTracker.Contracts.NetWorth;

/// <summary>
/// One account, card, debt or asset in the latest net worth.
/// </summary>
public class NetWorthItem
{
    /// <summary>
    /// Its name.
    /// </summary>
    [Description("The account, card, debt or asset's name")]
    public required string Name { get; init; }

    /// <summary>
    /// What it is.
    /// </summary>
    [Description("Whether it's an account, card, debt or asset")]
    public NetWorthItemKind Kind { get; init; }

    /// <summary>
    /// What it adds, negative for what's owed.
    /// </summary>
    [Description("What it adds to net worth, negative for what's owed")]
    public decimal Amount { get; init; }

    /// <summary>
    /// The ISO currency code <see cref="Amount"/> is in, null for the app's.
    /// </summary>
    [Description("The currency code the amount is in when it isn't the app's, e.g. EUR")]
    public string? Currency { get; init; }
}
