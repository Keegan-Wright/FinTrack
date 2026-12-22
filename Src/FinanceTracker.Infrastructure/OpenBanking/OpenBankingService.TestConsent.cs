#if DEBUG
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.OpenBanking;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Connections;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Infrastructure.OpenBanking;

// The Debug page's consent states, debug builds only
public partial class OpenBankingService
{
    /// <inheritdoc/>
    public async Task MoveTestConsentEndAsync(Guid connectionId, MoveTestConsentEnd change,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(change);

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        BankConnection connection = await context.BankConnections.OwnedBy(UserId)
            .Include(x => x.Authorisations)
            .SingleOrNotFoundAsync(x => x.Id == connectionId, "connection", cancellationToken);

        BankAggregator kind = change.Aggregator.ToDomain();

        BankAuthorisation authorisation = connection.AuthorisationThrough(kind)
                                          ?? throw new NotFoundException(
                                              $"No authorisation through {kind} the user can see was found.");

        authorisation.MoveConsentEndForTesting(DateTime.SpecifyKind(change.ConsentExpiresAt, DateTimeKind.Utc));
        await context.SaveChangesAsync(cancellationToken);
    }
}
#endif
