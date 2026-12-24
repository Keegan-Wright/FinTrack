using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.YearlyCosts;
using FinanceTracker.Domain.Calendar;
using FinanceTracker.Domain.SavingsGoals;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Domain.YearlyCosts;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Bills;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ContractYearlyCost = FinanceTracker.Contracts.YearlyCosts.YearlyCost;
using ContractYearlyCostSource = FinanceTracker.Contracts.YearlyCosts.YearlyCostSource;
using DomainBill = FinanceTracker.Domain.Bills.Bill;
using DomainYearlyCost = FinanceTracker.Domain.YearlyCosts.YearlyCost;
using SavingsGoalContract = FinanceTracker.Contracts.SavingsGoals.SavingsGoal;

namespace FinanceTracker.Infrastructure.YearlyCosts;

/// <inheritdoc cref="IYearlyCostsService"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IYearlyCostsService>]
public sealed class YearlyCostsService : ServiceBase<YearlyCostsService>, IYearlyCostsService
{
    private readonly TimeProvider _timeProvider;
    private readonly IAccountScope _accountScope;
    private readonly ISavingsGoalsService _savingsGoalsService;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="accountScope">Which accounts the user can see, for the bills shared with them.</param>
    /// <param name="savingsGoalsService">The user's savings goals, for what each has saved.</param>
    public YearlyCostsService(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<YearlyCostsService> logger,
        TimeProvider timeProvider, IAccountScope accountScope, ISavingsGoalsService savingsGoalsService)
        : base(currentUser, financeTrackerContextFactory, logger)
    {
        _timeProvider = timeProvider;
        _accountScope = accountScope;
        _savingsGoalsService = savingsGoalsService;
    }

    /// <inheritdoc/>
    public Task<Contracts.YearlyCosts.YearlyCosts> GetYearlyCostsAsync(CancellationToken cancellationToken) =>
        GetYearlyCostsAsync(ignoreView: false, cancellationToken);

    /// <inheritdoc/>
    public async Task<Contracts.YearlyCosts.YearlyCosts> GetYearlyCostsAsync(bool ignoreView,
        CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // As their view has them, Just me leaving out what belongs to someone else
        AccountsInView view;

        if (ignoreView)
        {
            view = await _accountScope.ResolveAllAsync(context, cancellationToken);
        }
        else
        {
            view = await _accountScope.ResolveAsync(context, cancellationToken);
        }

        List<VisibleItem<DomainBill>> bills = await SharedBills.ForAsync(context, UserId, view, cancellationToken);

        List<VisibleItem<CalendarEvent>> events = await SharedChosenItems.ForAsync(context, context.CalendarEvents,
            UserId, ShareItemType.CalendarEvent, view.IsJustMe, cancellationToken);

        Dictionary<Guid, SavingsGoalContract> goals = await _savingsGoalsService
            .GetSavingsGoalsAsync(cancellationToken)
            .ToDictionaryAsync(static x => x.Id, cancellationToken: cancellationToken);

        Dictionary<Guid, decimal> saved = goals.ToDictionary(static x => x.Key, static x => x.Value.Saved);

        IReadOnlyList<DomainYearlyCost> costs = YearlyCostCalculator.From(bills.Select(static x => x.Item),
            events.Select(static x => x.Item), saved, _timeProvider.Today);

        HashSet<Guid> own = [
            .. bills.Where(static x => x.IsOwn).Select(static x => x.Item.Id),
            .. events.Where(static x => x.IsOwn).Select(static x => x.Item.Id)
        ];

        return new Contracts.YearlyCosts.YearlyCosts
        {
            Costs = [.. costs.Select(x => ToContract(x, goals, own.Contains(x.SourceId)))],
            SetAsidePerMonth = costs.Sum(static x => x.SetAsidePerMonth)
        };
    }

    /// <inheritdoc/>
    public async Task<Contracts.YearlyCosts.YearlyCosts> SetBillGoalAsync(Guid billId, SaveYearlyCostGoal goal,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(goal);
        DateOnly today = _timeProvider.Today;

        await using (FinanceTrackerContext context =
                     await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken))
        {
            DomainBill bill = await context.Bills.OwnedBy(UserId)
                                  .SingleOrDefaultAsync(x => x.Id == billId, cancellationToken)
                              ?? throw new NotFoundException($"No bill {billId}.");

            if (goal.CreateSavingsGoal)
            {
                SavingsGoal created = NewGoalFor(bill, today);
                context.SavingsGoals.Add(created);
                bill.LinkSavingsGoal(created, today);
            }
            else if (goal.SavingsGoalId is { } goalId)
            {
                SavingsGoal existing = await context.SavingsGoals.OwnedBy(UserId)
                                           .SingleOrDefaultAsync(x => x.Id == goalId, cancellationToken)
                                       ?? throw new NotFoundException($"No savings goal {goalId}.");

                bill.LinkSavingsGoal(existing, today);
            }
            else
            {
                bill.UnlinkSavingsGoal();
            }

            await context.SaveChangesAsync(cancellationToken);
        }

        return await GetYearlyCostsAsync(cancellationToken);
    }

    /// <summary>
    /// A goal named after the bill, putting aside what's needed each month to have its next payment by its date.
    /// </summary>
    /// <param name="bill">The bill.</param>
    /// <param name="today">Today where the user is.</param>
    private SavingsGoal NewGoalFor(DomainBill bill, DateOnly today)
    {
        decimal monthly = 0;

        if (bill.NextDue(today) is { } next)
        {
            monthly = YearlyCostCalculator.SetAside(bill.ExpectedOn(next), 0, today, next);
        }

        return new SavingsGoal(UserId, bill.Name, 0, monthly, 0, null);
    }

    /// <param name="cost">The cost.</param>
    /// <param name="goals">The user's goals, by id, for its goal's name.</param>
    /// <param name="canChange">Whether it's the user's own.</param>
    private static ContractYearlyCost ToContract(DomainYearlyCost cost,
        Dictionary<Guid, SavingsGoalContract> goals, bool canChange)
    {
        string? goalName = null;

        if (cost.SavingsGoalId is { } goalId && goals.TryGetValue(goalId, out SavingsGoalContract? goal))
        {
            goalName = goal.Name;
        }

        return new ContractYearlyCost
        {
            Source = Enum.Parse<ContractYearlyCostSource>(cost.Source.ToString()),
            SourceId = cost.SourceId,
            Name = cost.Name,
            Amount = cost.Amount,
            NextOn = cost.NextOn,
            TimesAYear = cost.TimesAYear,
            SavingsGoalId = cost.SavingsGoalId,
            SavingsGoalName = goalName,
            Saved = cost.Saved,
            SetAsidePerMonth = cost.SetAsidePerMonth,
            CanChange = canChange
        };
    }
}
