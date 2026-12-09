using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Infrastructure.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinanceTracker.Infrastructure.OpenBanking.Transfers;

/// <summary>
/// The user saying whether transactions are transfers, one at a time or in bulk, with the other half of each pair
/// answered with it.
/// </summary>
internal static class TransferDecisions
{
    /// <summary>
    /// Marks <paramref name="transaction"/> as a transfer. Confirming a suggested pair confirms both halves, otherwise
    /// the other half would wait for review alone.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="partner">The other half that names it back, null for none.</param>
    /// <param name="decidedAt">When.</param>
    public static void MarkAsTransfer(BankTransaction transaction, BankTransaction? partner, DateTime decidedAt)
    {
        transaction.MarkAsTransfer(decidedAt);
        partner?.MarkAsTransfer(decidedAt);
    }

    /// <summary>
    /// Marks <paramref name="transaction"/> as not a transfer. The other half was only a transfer because of this
    /// one, so FinTrack decides about it again.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="partner">The other half that names it back, null for none.</param>
    /// <param name="decidedAt">When.</param>
    public static void MarkNotATransfer(BankTransaction transaction, BankTransaction? partner, DateTime decidedAt)
    {
        transaction.MarkNotATransfer(decidedAt);
        partner?.ClearTransfer(DecisionSource.User);
    }

    /// <summary>
    /// The other half of <paramref name="transaction"/>'s pair, when it names this one back. It may be on an account
    /// the user can't see, one the owner keeps private, or the other person's across a link. It's half of the same
    /// pair, so it's answered with it.
    /// </summary>
    /// <param name="context">The context to work through, tracking it.</param>
    /// <param name="transaction">The transaction.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<BankTransaction?> PartnerAsync(FinanceTrackerContext context,
        BankTransaction transaction, CancellationToken cancellationToken)
    {
        if (transaction.Transfer?.PartnerTransactionId is not { } partnerId)
        {
            return null;
        }

        BankTransaction? partner =
            await context.BankTransactions.SingleOrDefaultAsync(x => x.Id == partnerId, cancellationToken);

        // Only a partner that names this one back is half of the same pair
        if (partner?.Transfer?.PartnerTransactionId != transaction.Id)
        {
            return null;
        }

        return partner;
    }

    /// <summary>
    /// Re-matches around <paramref name="affected"/> as <paramref name="ownerId"/>, whose transactions they are, so
    /// it's among their accounts, the other person's included only on their side.
    /// </summary>
    /// <param name="userId">Who decided.</param>
    /// <param name="ownerId">The owner it runs as.</param>
    /// <param name="affected">The transactions the decisions changed.</param>
    /// <param name="transferMatchingService">Matches for <paramref name="userId"/>.</param>
    /// <param name="serviceScopeFactory">Makes the owner's scope when it's someone else.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task MatchAroundAsOwnerAsync(Guid userId, Guid ownerId, HashSet<Guid> affected,
        ITransferMatchingService transferMatchingService, IServiceScopeFactory serviceScopeFactory,
        CancellationToken cancellationToken)
    {
        if (ownerId == userId)
        {
            await transferMatchingService.MatchAroundAsync(affected, cancellationToken);
            return;
        }

        await using AsyncServiceScope scope = serviceScopeFactory.CreateUserScope(ownerId);
        await scope.ServiceProvider.GetRequiredService<ITransferMatchingService>()
            .MatchAroundAsync(affected, cancellationToken);
    }
}
