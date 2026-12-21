using FinanceTracker.Contracts.Renewals;

namespace FinanceTracker.Contracts.Services;

/// <summary>
/// The user's renewals, e.g. insurance, MOTs and passports, their own and those shared with them.
/// </summary>
public interface IRenewalsService
{
    /// <summary>
    /// Every renewal the user sees, soonest due first.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<List<Renewal>> GetRenewalsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Renewal <paramref name="id"/>.
    /// </summary>
    /// <param name="id">Its id.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<Renewal> GetRenewalAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Adds a renewal.
    /// </summary>
    /// <param name="renewal">What it is and when it's due.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<Renewal> AddRenewalAsync(SaveRenewal renewal, CancellationToken cancellationToken);

    /// <summary>
    /// Changes renewal <paramref name="id"/>, their own or one shared with them with changes allowed.
    /// </summary>
    /// <param name="id">Its id.</param>
    /// <param name="renewal">What it is and when it's due.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<Renewal> UpdateRenewalAsync(Guid id, SaveRenewal renewal, CancellationToken cancellationToken);

    /// <summary>
    /// Says renewal <paramref name="id"/> was renewed, moving it on to its next date.
    /// </summary>
    /// <param name="id">Its id.</param>
    /// <param name="renew">When it was renewed.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<Renewal> RenewAsync(Guid id, RenewRenewal renew, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes renewal <paramref name="id"/>, the user's own, with its documents.
    /// </summary>
    /// <param name="id">Its id.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task DeleteRenewalAsync(Guid id, CancellationToken cancellationToken);
}
