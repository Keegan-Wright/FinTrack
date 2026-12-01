namespace FinanceTracker.Infrastructure.Common.Accounts;

/// <summary>
/// Reads the accounts the signed in user sees for modules, their own and those shared with them, without their
/// transactions. Never their sort codes, account numbers or payment references.
/// </summary>
public interface IAccountReader
{
    /// <summary>
    /// Each account the user sees, by bank then name.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<List<AccountInfo>> GetAccountsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// The standing orders and direct debits on the accounts the user sees, by who they pay.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<List<RegularPayment>> GetRegularPaymentsAsync(CancellationToken cancellationToken);
}
