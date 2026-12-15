namespace FinanceTracker.Infrastructure.HouseholdMembers;

/// <summary>
/// Makes sure each user is a member of their own household, so their income counts towards the household's and
/// things can belong to them.
/// </summary>
public interface ISelfHouseholdMembers
{
    /// <summary>
    /// Adds <paramref name="userId"/> to their own household when they aren't in it yet, for a user just registered.
    /// </summary>
    /// <param name="userId">The user.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task EnsureForAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>
    /// Adds every user who isn't in their own household yet, run at startup for those registered before.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    Task EnsureForEveryoneAsync(CancellationToken cancellationToken);
}
