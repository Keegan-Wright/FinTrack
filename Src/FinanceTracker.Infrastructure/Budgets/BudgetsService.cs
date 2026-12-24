using System.Runtime.CompilerServices;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.PayPeriods;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Caching;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.PayPeriods;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Budget = FinanceTracker.Contracts.Budgets.Budget;
using BudgetMove = FinanceTracker.Contracts.Budgets.BudgetMove;
using ContractSavingsGoal = FinanceTracker.Contracts.SavingsGoals.SavingsGoal;
using DomainBudget = FinanceTracker.Domain.Budgeting.Budget;
using DomainBudgetMove = FinanceTracker.Domain.Budgeting.BudgetMove;

namespace FinanceTracker.Infrastructure.Budgets;

/// <inheritdoc cref="IBudgetsService"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IBudgetsService>]
public partial class BudgetsService : ServiceBase<BudgetsService>, IBudgetsService
{
    private readonly TimeProvider _timeProvider;
    private readonly ISavingsGoalsService _savingsGoalsService;
    private readonly IUserResultCache _userResultCache;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="savingsGoalsService">The user's savings goals, for what's saved for their one-off budgets.</param>
    /// <param name="userResultCache">Keeps what budgets spent in finished months.</param>
    public BudgetsService(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<BudgetsService> logger,
        TimeProvider timeProvider, ISavingsGoalsService savingsGoalsService, IUserResultCache userResultCache)
        : base(currentUser, financeTrackerContextFactory, logger)
    {
        _timeProvider = timeProvider;
        _savingsGoalsService = savingsGoalsService;
        _userResultCache = userResultCache;
    }

    /// <summary>
    /// The month today's period is named after, which can be the next calendar month once the pay is in, e.g.
    /// November from pay on 30 October.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<BudgetMonth> CurrentMonthAsync(FinanceTrackerContext context,
        CancellationToken cancellationToken)
    {
        DateOnly today = _timeProvider.Today;
        PayCalendar calendar = await PayCalendars.ForUserAsync(context, UserId, today, cancellationToken);

        return BudgetCalculator.MonthOf(today, calendar);
    }

    /// <inheritdoc/>
    public Task<BudgetMonthOverview> GetMonthAsync(int year, int month, CancellationToken cancellationToken) =>
        GetMonthAsync(year, month, ignoreView: false, cancellationToken);

    /// <inheritdoc/>
    public async Task<BudgetMonthOverview> GetMonthAsync(int year, int month, bool ignoreView,
        CancellationToken cancellationToken)
    {
        BudgetMonth target = new(year, month);

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // Their own and those shared with them, in their own pay periods, Just me leaving out someone else's
        List<VisibleItem<DomainBudget>> visible = await VisibleAsync(context, cancellationToken);
        IReadOnlySet<Guid>? justMe = null;

        if (!ignoreView)
        {
            justMe = await HouseholdBelonging.JustMeAsync(context, UserId, cancellationToken);
        }

        List<VisibleItem<DomainBudget>> inView = visible
            .Where(x => justMe is null || HouseholdBelonging.KeepsInJustMe(x.Item, justMe, x.IsOwn))
            .ToList();

        // One-off budgets have no months, they only keep what they count out of these when asked to
        List<VisibleItem<DomainBudget>> running = inView
            .Where(x => !x.Item.IsOneOff && x.Item.FirstMonth <= target)
            .ToList();

        OneOffBudgetKeepOut keepOut = new(inView.Select(static x => x.Item));

        TimeZoneInfo timeZone = _timeProvider.LocalTimeZone;
        DateOnly today = _timeProvider.Today;
        PayCalendar calendar = await PayCalendars.ForUserAsync(context, UserId, today, cancellationToken);
        BudgetWorkings workings = new(calendar, timeZone, today);

        // Those carrying what's left over have their finished months cached, which can reach past the month's
        List<VisibleItem<DomainBudget>> carrying =
            BudgetPastSpending.Carrying(inView, BudgetPastSpending.LastFinished(workings));

        List<VisibleItem<DomainBudget>> workedOut = running.UnionBy(carrying, static x => x.Item.Id).ToList();

        Dictionary<Guid, BudgetSharing> sharing =
            await BudgetCoverage.SharingAsync(context, UserId, workedOut, cancellationToken);

        Dictionary<Guid, AccountsInView> views =
            await BudgetTransactions.ViewsAsync(context, workedOut, sharing, cancellationToken);

        Dictionary<Guid, Dictionary<BudgetMonth, decimal>> spentBefore = await BudgetPastSpending.ForAsync(context,
            _userResultCache, UserId, inView, carrying, sharing, views, justMe is not null, workings,
            cancellationToken);

        Dictionary<Guid, BudgetSpending> spending = await BudgetTransactions.SpendingAsync(context, UserId, running,
            sharing, views, budgets => BudgetTransactions.DaysNeeded(budgets, target, calendar, spentBefore),
            cancellationToken);

        // Every move to or from them, whoever made it and wherever it went, as each is part of what a budget has
        List<DomainBudgetMove> moves =
            await BudgetMoves.OfAsync(context, running.Select(static x => x.Item.Id).ToList(), cancellationToken);

        List<BudgetStatus> statuses = running
            .Select(x => BudgetMapper.ToContract(x.Item,
                BudgetCalculator.ForMonth(x.Item, spending[x.Item.Id].Transactions, target, timeZone, today,
                    calendar, spending[x.Item.Id].ShownCopies, moves, keepOut,
                    spentBefore.GetValueOrDefault(x.Item.Id))!,
                sharing[x.Item.Id]))
            .OrderBy(static x => x.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        // What's left unbudgeted is theirs, from their own spending and budgets, one-off budgets covering what they
        // count. It's only the month's, so no budget is passed to reach further back
        List<DomainBudget> own = inView
            .Where(x => x.IsOwn && (x.Item.IsOneOff || x.Item.FirstMonth <= target))
            .Select(static x => x.Item)
            .ToList();

        List<BankTransaction> ownSpending = await BudgetTransactions.LoadAsync(context,
            BudgetTransactions.Own(context, UserId), BudgetTransactions.DaysNeeded([], target, calendar, spentBefore),
            cancellationToken);

        PayPeriod period = calendar.Named(target.Year, target.Month);
        bool isCurrent = target == BudgetCalculator.MonthOf(today, calendar);

        List<DomainBudgetMove> movesThisMonth = moves
            .Where(x => x.Month == target)
            .OrderByDescending(static x => x.Created)
            .ToList();

        return new BudgetMonthOverview
        {
            Month = target.FirstDay,
            Start = period.Start,
            End = period.End,
            IsCurrent = isCurrent,
            Budgets = statuses,
            Moves = await BudgetMoves.ToContractAsync(context, UserId, movesThisMonth, visible, target, isCurrent,
                cancellationToken),
            Unbudgeted = BudgetCalculator.Unbudgeted(own, ownSpending, target, timeZone, calendar)
        };
    }

    /// <inheritdoc/>
    public IAsyncEnumerable<Budget> GetBudgetsAsync(CancellationToken cancellationToken) =>
        BudgetsOfKindAsync(oneOff: false, cancellationToken);

    /// <inheritdoc/>
    public IAsyncEnumerable<Budget> GetOneOffBudgetsAsync(CancellationToken cancellationToken) =>
        BudgetsOfKindAsync(oneOff: true, cancellationToken);

    /// <inheritdoc/>
    public Task<List<OneOffBudgetStatus>> GetOneOffStatusesAsync(CancellationToken cancellationToken) =>
        GetOneOffStatusesAsync(ignoreView: false, cancellationToken);

    /// <inheritdoc/>
    public async Task<List<OneOffBudgetStatus>> GetOneOffStatusesAsync(bool ignoreView,
        CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        IReadOnlySet<Guid>? justMe = null;

        if (!ignoreView)
        {
            justMe = await HouseholdBelonging.JustMeAsync(context, UserId, cancellationToken);
        }

        List<VisibleItem<DomainBudget>> oneOffs = (await VisibleAsync(context, cancellationToken))
            .Where(static x => x.Item.IsOneOff)
            .Where(x => justMe is null || HouseholdBelonging.KeepsInJustMe(x.Item, justMe, x.IsOwn))
            .ToList();

        TimeZoneInfo timeZone = _timeProvider.LocalTimeZone;
        DateOnly today = _timeProvider.Today;

        Dictionary<Guid, BudgetSharing> sharing =
            await BudgetCoverage.SharingAsync(context, UserId, oneOffs, cancellationToken);

        Dictionary<Guid, AccountsInView> views =
            await BudgetTransactions.ViewsAsync(context, oneOffs, sharing, cancellationToken);

        Dictionary<Guid, BudgetSpending> spending = await BudgetTransactions.SpendingAsync(context, UserId, oneOffs,
            sharing, views, budgets => BudgetTransactions.DaysCounted(budgets, today), cancellationToken);

        Dictionary<Guid, ContractSavingsGoal> goals =
            await OneOffBudgetGoals.GoalsForAsync(_savingsGoalsService, oneOffs, cancellationToken);

        List<OneOffBudgetStatus> statuses = [];

        foreach (VisibleItem<DomainBudget> oneOff in oneOffs)
        {
            BudgetSpending spent = spending[oneOff.Item.Id];

            OneOffBudgetResult result = BudgetCalculator.ForOneOff(oneOff.Item, spent.Transactions, timeZone, today,
                spent.ShownCopies);

            statuses.Add(BudgetMapper.ToContract(oneOff.Item, result, today, sharing[oneOff.Item.Id],
                OneOffBudgetGoals.GoalOf(oneOff, goals)));
        }

        return
        [
            .. statuses.Where(static x => x.State == OneOffBudgetState.Running).OrderBy(static x => x.EndsOn),
            .. statuses.Where(static x => x.State == OneOffBudgetState.Upcoming).OrderBy(static x => x.StartsOn),
            .. statuses.Where(static x => x.State == OneOffBudgetState.Ended)
                .OrderByDescending(static x => x.EndsOn)
        ];
    }

    /// <summary>
    /// The user's monthly budgets or their one-off ones, by name.
    /// </summary>
    /// <param name="oneOff">Whether to give the one-off ones.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async IAsyncEnumerable<Budget> BudgetsOfKindAsync(bool oneOff,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // Their own and those shared with them, whichever view they chose, so any can be picked. Names are encrypted,
        // so they're ordered once decrypted
        List<VisibleItem<DomainBudget>> budgets = (await VisibleAsync(context, cancellationToken))
            .Where(x => x.Item.IsOneOff == oneOff)
            .ToList();

        IReadOnlySet<Guid>? justMe = await HouseholdBelonging.JustMeAsync(context, UserId, cancellationToken);

        Dictionary<Guid, BudgetSharing> sharing =
            await BudgetCoverage.SharingAsync(context, UserId, budgets, cancellationToken);

        BudgetMonth currentMonth = await CurrentMonthAsync(context, cancellationToken);

        foreach (VisibleItem<DomainBudget> budget in budgets
                     .OrderBy(static x => x.Item.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            yield return BudgetMapper.ToContract(budget.Item, currentMonth, sharing[budget.Item.Id],
                justMe is null || HouseholdBelonging.KeepsInJustMe(budget.Item, justMe, budget.IsOwn));
        }
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<BudgetAccount> GetAccountsAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        Dictionary<Guid, string> labels = await BudgetCoverage.AccountLabelsAsync(context, UserId, cancellationToken);

        foreach ((Guid accountId, string name) in labels.OrderBy(static x => x.Value, StringComparer.CurrentCulture))
        {
            yield return new BudgetAccount { AccountId = accountId, Name = name };
        }
    }

    /// <inheritdoc/>
    public async Task<Budget> GetBudgetAsync(Guid id, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        VisibleItem<DomainBudget> budget = await VisibleAsync(context, id, mustChange: false, cancellationToken);

        Dictionary<Guid, BudgetSharing> sharing =
            await BudgetCoverage.SharingAsync(context, UserId, [budget], cancellationToken);

        return BudgetMapper.ToContract(budget.Item, await CurrentMonthAsync(context, cancellationToken),
            sharing[id]);
    }

    /// <inheritdoc/>
    public async Task<Budget> AddBudgetAsync(SaveBudget budget, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        await BudgetCoverage.EnsureTagsAreTheUsersAsync(context, UserId, budget.TagIds, cancellationToken);

        Dictionary<Guid, string> accounts = await BudgetCoverage.AccountLabelsAsync(context, UserId, cancellationToken);

        if (budget.AccountIds.Exists(x => !accounts.ContainsKey(x)))
        {
            throw new DomainRuleException("A budget can only cover accounts the user sees.");
        }

        BudgetMonth currentMonth = await CurrentMonthAsync(context, cancellationToken);

        DomainBudget newBudget = NewBudget(budget, currentMonth);
        newBudget.CountTransfersOut(budget.CountsTransfersOut && budget.AccountIds.Count > 0);

        await HouseholdBelonging.BelongToAsync(context, newBudget, UserId, budget.BelongsToHouseholdMemberId,
            cancellationToken);

        await OneOffBudgetGoals.SaveUpForAsync(context, UserId, _timeProvider.Today, newBudget, budget,
            cancellationToken);

        context.Budgets.Add(newBudget);
        await OneOffBudgetGoals.SaveAsync(context, budget, cancellationToken);
        Logger.LogChanged(UserId, "created", "budget", newBudget.Id);

        Dictionary<Guid, string> accountNames = BudgetCoverage.NamesOf(newBudget.AccountIds, accounts);
        BudgetSharing sharing = new(null, true, false, [], [], accountNames, []);

        return BudgetMapper.ToContract(newBudget, currentMonth, sharing);
    }

    /// <inheritdoc/>
    public async Task<Budget> UpdateBudgetAsync(Guid id, SaveBudget budget, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // Their own, or one shared with them with changes allowed, covering only tags and accounts they may
        VisibleItem<DomainBudget> visible = await VisibleAsync(context, id, mustChange: true, cancellationToken);
        DomainBudget updated = await context.Budgets.SingleAsync(x => x.Id == id, cancellationToken);
        context.RecordSharedChange(UserId, updated, SharedThing.Budget, SharedChange.Changed);
        BudgetMonth currentMonth = await CurrentMonthAsync(context, cancellationToken);

        // Once a one-off has ended it's a record of how it went, so what it covered stays, unless that's all gone
        bool hasEnded = updated.IsOneOff &&
                        BudgetMapper.StateOn(updated.OneOff, _timeProvider.Today) == OneOffBudgetState.Ended;

        updated.Rename(budget.Name);
        ChangeAmount(updated, budget, currentMonth, hasEnded);

        if (!hasEnded || updated.CoversNothing)
        {
            IReadOnlySet<Guid> choices =
                await BudgetCoverage.TagChoicesForAsync(context, UserId, visible, cancellationToken);

            IReadOnlySet<Guid> accountChoices =
                await BudgetCoverage.AccountChoicesForAsync(context, UserId, visible, cancellationToken);

            updated.ReplaceCoverage(budget.TagIds, choices, budget.AccountIds, accountChoices);
            updated.CountTransfersOut(budget.CountsTransfersOut && budget.AccountIds.Count > 0);
        }

        if (!hasEnded)
        {
            await HouseholdBelonging.BelongToAsync(context, updated, UserId, budget.BelongsToHouseholdMemberId,
                cancellationToken);

            // Its goal is its owner's, so it isn't for someone it's shared with to change
            if (visible.IsOwn)
            {
                await OneOffBudgetGoals.SaveUpForAsync(context, UserId, _timeProvider.Today, updated, budget,
                    cancellationToken);
            }
            else
            {
                await OneOffBudgetGoals.AimGoalAsync(context, updated, _timeProvider.Today, cancellationToken);
            }
        }

        await OneOffBudgetGoals.SaveAsync(context, budget, cancellationToken);
        Logger.LogChanged(UserId, "updated", "budget", id);

        Dictionary<Guid, BudgetSharing> sharing =
            await BudgetCoverage.SharingAsync(context, UserId, [visible with { Item = updated }], cancellationToken);

        return BudgetMapper.ToContract(updated, currentMonth, sharing[id]);
    }

    /// <summary>
    /// The user's new budget, a one-off when it has days and a total.
    /// </summary>
    /// <param name="budget">What was asked for.</param>
    /// <param name="currentMonth">The month a monthly one runs from.</param>
    private DomainBudget NewBudget(SaveBudget budget, BudgetMonth currentMonth)
    {
        if (budget.OneOff is { } oneOff)
        {
            return new DomainBudget(UserId, budget.Name, budget.TagIds, budget.AccountIds,
                BudgetMapper.ToDomain(oneOff));
        }

        return new DomainBudget(UserId, budget.Name, budget.TagIds, budget.AccountIds, budget.MonthlyLimit,
            currentMonth, BudgetMapper.ToDomain(budget.RolloverMode));
    }

    /// <summary>
    /// Changes a one-off budget's days and total, only its total once it's ended, or a monthly one's limit and
    /// rollover.
    /// </summary>
    /// <param name="updated">The budget.</param>
    /// <param name="budget">What was asked for.</param>
    /// <param name="currentMonth">The month a new limit applies from, the months before keep the one they had.</param>
    /// <param name="hasEnded">Whether it's a one-off that's ended.</param>
    /// <exception cref="DomainRuleException">It would turn a monthly budget into a one-off or back.</exception>
    private static void ChangeAmount(DomainBudget updated, SaveBudget budget, BudgetMonth currentMonth, bool hasEnded)
    {
        if (budget.OneOff is null)
        {
            updated.ChangeRolloverMode(BudgetMapper.ToDomain(budget.RolloverMode));
            updated.ChangeLimit(budget.MonthlyLimit, currentMonth);

            return;
        }

        OneOffBudgetDetails details = BudgetMapper.ToDomain(budget.OneOff);

        if (hasEnded)
        {
            OneOffBudgetDetails ended = updated.OneOff!;

            details = new OneOffBudgetDetails(ended.StartsOn, ended.EndsOn, ended.CountsFrom, details.Total,
                ended.KeepsOutOfMonthly);
        }

        updated.ChangeOneOff(details);
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<BudgetMove> GetMovesAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        List<VisibleItem<DomainBudget>> visible = await VisibleAsync(context, cancellationToken);
        List<Guid> own = visible.Where(static x => x.IsOwn).Select(static x => x.Item.Id).ToList();

        List<DomainBudgetMove> moves = (await BudgetMoves.OfAsync(context, own, cancellationToken))
            .OrderByDescending(static x => x.Created)
            .ToList();

        BudgetMonth currentMonth = await CurrentMonthAsync(context, cancellationToken);

        foreach (BudgetMove move in await BudgetMoves.ToContractAsync(context, UserId, moves, visible, currentMonth,
                     isCurrent: true, cancellationToken))
        {
            yield return move;
        }
    }

    /// <inheritdoc/>
    public async Task<BudgetMove> MoveMoneyAsync(MoveBudgetMoney move, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // Both theirs to change, so a shared budget only moves money for those it's shared with to change
        List<VisibleItem<DomainBudget>> visible = await VisibleAsync(context, cancellationToken);
        VisibleItem<DomainBudget> from = BudgetMoves.ChangeableIn(visible, move.FromBudgetId);
        VisibleItem<DomainBudget> to = BudgetMoves.ChangeableIn(visible, move.ToBudgetId);

        if (from.Item.IsOneOff || to.Item.IsOneOff)
        {
            throw new DomainRuleException(
                "Money can't be moved to or from a one-off budget, change its total instead.");
        }

        // Only this month, the months before stay as they were
        BudgetMonth currentMonth = await CurrentMonthAsync(context, cancellationToken);

        if (from.Item.FirstMonth > currentMonth || to.Item.FirstMonth > currentMonth)
        {
            throw new DomainRuleException("Money can only be moved between budgets that have started.");
        }

        DomainBudgetMove added = new(UserId, currentMonth, from.Item.Id, to.Item.Id, move.Amount, move.Note);
        context.BudgetMoves.Add(added);
        context.RecordSharedChange(UserId, from.Item, SharedThing.Budget, SharedChange.Changed);
        context.RecordSharedChange(UserId, to.Item, SharedThing.Budget, SharedChange.Changed);

        await context.SaveChangesAsync(cancellationToken);

        Logger.LogChanged(UserId, "created", "budget move", added.Id);

        List<BudgetMove> moved = await BudgetMoves.ToContractAsync(context, UserId, [added], visible, currentMonth,
            isCurrent: true, cancellationToken);

        return moved.Single();
    }

    /// <inheritdoc/>
    public async Task UndoMoveAsync(Guid id, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        DomainBudgetMove? move = await context.BudgetMoves.SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        List<VisibleItem<DomainBudget>> visible = await VisibleAsync(context, cancellationToken);
        BudgetMonth currentMonth = await CurrentMonthAsync(context, cancellationToken);

        Dictionary<Guid, VisibleItem<DomainBudget>> byId = visible.ToDictionary(static x => x.Item.Id);

        if (move is null || !BudgetMoves.CanUndo(move, byId, currentMonth, isCurrent: true))
        {
            throw new NotFoundException($"No budget move {id} the user can undo was found.");
        }

        context.BudgetMoves.Remove(move);
        await context.SaveChangesAsync(cancellationToken);
        Logger.LogChanged(UserId, "deleted", "budget move", id);
    }

    /// <inheritdoc/>
    public async Task DeleteBudgetAsync(Guid id, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        DomainBudget budget = await context.Budgets.OwnedBy(UserId)
            .SingleOrNotFoundAsync(x => x.Id == id, "budget", cancellationToken);

        context.Budgets.Remove(budget);
        await context.SaveChangesAsync(cancellationToken);
        Logger.LogChanged(UserId, "deleted", "budget", id);
    }

    /// <summary>
    /// Every budget the user sees, their own and those shared with them.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private Task<List<VisibleItem<DomainBudget>>> VisibleAsync(FinanceTrackerContext context,
        CancellationToken cancellationToken) =>
        SharedChosenItems.ForAsync(context, context.Budgets, UserId, ShareItemType.Budget, justMe: false,
            cancellationToken);

    /// <summary>
    /// Budget <paramref name="id"/>, the user's own or one shared with them.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="id">Its id.</param>
    /// <param name="mustChange">Whether they must be allowed to change it.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="InvalidOperationException">They can't see it, or can't change it.</exception>
    private async Task<VisibleItem<DomainBudget>> VisibleAsync(FinanceTrackerContext context, Guid id,
        bool mustChange, CancellationToken cancellationToken)
    {
        VisibleItem<DomainBudget>? budget = (await VisibleAsync(context, cancellationToken))
            .SingleOrDefault(x => x.Item.Id == id);

        if (budget is null || (mustChange && !budget.CanChange))
        {
            throw new NotFoundException($"No budget {id} the user can see or change was found.");
        }

        return budget;
    }

}
