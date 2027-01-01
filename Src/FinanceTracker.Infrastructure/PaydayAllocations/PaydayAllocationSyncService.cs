using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.PaydayAllocations;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.PaydayAllocations;

/// <inheritdoc cref="IPaydayAllocationSyncService"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IPaydayAllocationSyncService>]
public class PaydayAllocationSyncService : ServiceBase<PaydayAllocationSyncService>, IPaydayAllocationSyncService
{
    private readonly TimeProvider _timeProvider;
    private readonly IAccountScope _accountScope;
    private readonly IBudgetsService _budgetsService;
    private readonly ISavingsGoalsService _savingsGoalsService;
    private readonly IDebtsService _debtsService;
    private readonly IBillsService _billsService;
    private readonly IYearlyCostsService _yearlyCostsService;

    /// <param name="currentUser">The user whose allocation it is.</param>
    /// <param name="financeTrackerContextFactory">Makes contexts.</param>
    /// <param name="logger">Logs what happens.</param>
    /// <param name="timeProvider">Today.</param>
    /// <param name="accountScope">Which accounts the user can see.</param>
    /// <param name="budgetsService">The user's budgets.</param>
    /// <param name="savingsGoalsService">The user's savings goals.</param>
    /// <param name="debtsService">The user's debts.</param>
    /// <param name="billsService">The user's bills.</param>
    /// <param name="yearlyCostsService">Gives what to put aside for yearly costs.</param>
    public PaydayAllocationSyncService(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory,
        ILogger<PaydayAllocationSyncService> logger, TimeProvider timeProvider, IAccountScope accountScope,
        IBudgetsService budgetsService, ISavingsGoalsService savingsGoalsService, IDebtsService debtsService,
        IBillsService billsService, IYearlyCostsService yearlyCostsService)
        : base(currentUser, financeTrackerContextFactory, logger)
    {
        _timeProvider = timeProvider;
        _accountScope = accountScope;
        _budgetsService = budgetsService;
        _savingsGoalsService = savingsGoalsService;
        _debtsService = debtsService;
        _billsService = billsService;
        _yearlyCostsService = yearlyCostsService;
    }

    /// <inheritdoc/>
    public async Task<bool> RefreshAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        PaydayAllocation? allocation = await context.PaydayAllocations.OwnedBy(UserId).AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);

        if (allocation is null)
        {
            return false;
        }

        PaydayAllocationWorkings workings = new(UserId, _timeProvider, _accountScope, _budgetsService,
            _savingsGoalsService, _debtsService, _billsService, _yearlyCostsService);

        await workings.WorkOutAsync(context, allocation, PaydayRecordUse.Track, cancellationToken);

        int saved = await context.SaveChangesAsync(cancellationToken);

        return saved > 0;
    }
}
