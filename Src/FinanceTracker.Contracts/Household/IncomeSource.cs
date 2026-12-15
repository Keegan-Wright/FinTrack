namespace FinanceTracker.Contracts.Household;

/// <summary>
/// Where a person's income in the household income comes from.
/// </summary>
public enum IncomeSource
{
    /// <summary>
    /// Nothing is known, so they add nothing.
    /// </summary>
    None = 0,

    /// <summary>
    /// Their pay as found in their transactions, the user's own or a linked person's whose pay account is shared.
    /// </summary>
    Pay = 1,

    /// <summary>
    /// The monthly income given for them on the Household page.
    /// </summary>
    Entered = 2
}
