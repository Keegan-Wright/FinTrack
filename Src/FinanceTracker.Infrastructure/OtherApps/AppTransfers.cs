namespace FinanceTracker.Infrastructure.OtherApps;

/// <summary>
/// Transfers between two of another app's accounts, which often have no description of their own.
/// </summary>
internal static class AppTransfers
{
    /// <summary>
    /// What one is described as, e.g. Transfer to Savings, null when it isn't one.
    /// </summary>
    /// <param name="account">The other account, null when it isn't one.</param>
    /// <param name="amount">The amount, negative for money going out.</param>
    public static string? Describe(string? account, decimal amount)
    {
        if (account is null)
        {
            return null;
        }

        if (amount < 0)
        {
            return $"Transfer to {account}";
        }

        return $"Transfer from {account}";
    }
}
