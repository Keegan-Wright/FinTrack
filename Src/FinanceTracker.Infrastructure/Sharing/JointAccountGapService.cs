using FinanceTracker.Domain.Sharing;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.OpenBanking.Transfers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.Sharing;

/// <inheritdoc cref="IJointAccountGapService"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IJointAccountGapService>]
public sealed class JointAccountGapService : ServiceBase<JointAccountGapService>, IJointAccountGapService
{
    private readonly TimeProvider _timeProvider;
    private readonly ITransferMatchingService _transferMatchingService;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="transferMatchingService">Matches transfers.</param>
    public JointAccountGapService(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<JointAccountGapService> logger,
        TimeProvider timeProvider, ITransferMatchingService transferMatchingService)
        : base(currentUser, financeTrackerContextFactory, logger)
    {
        _timeProvider = timeProvider;
        _transferMatchingService = transferMatchingService;
    }

    /// <inheritdoc/>
    public async Task RefreshAsync(CancellationToken cancellationToken)
    {
        List<Guid> changed = [];

        await using (FinanceTrackerContext context =
                     await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken))
        {
            Guid userId = UserId;

            List<JointAccount> joints = await (
                    from joint in context.JointAccounts
                    join shown in context.BankAccounts on joint.ShownAccountId equals shown.Id
                    join hidden in context.BankAccounts on joint.HiddenAccountId equals hidden.Id
                    where shown.UserId == userId || hidden.UserId == userId
                    select joint)
                .ToListAsync(cancellationToken);

            DateTime now = _timeProvider.UtcNow;

            foreach (JointAccount joint in joints)
            {
                changed.AddRange(await JointAccountGaps.RefreshAsync(context, joint, now, cancellationToken));
            }

            await context.SaveChangesAsync(cancellationToken);
        }

        // The pairs either of them sees around what filled in or stopped filling in
        if (changed.Count > 0)
        {
            await _transferMatchingService.MatchAroundAsync(changed.Distinct().ToList(), cancellationToken);
        }
    }
}
