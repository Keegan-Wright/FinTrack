using System.Globalization;
using System.Runtime.CompilerServices;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.Money;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.PayPeriods;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Domain.YearlyCosts;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Common.Persistence;
using FinanceTracker.Infrastructure.PayPeriods;
using FinanceTracker.Infrastructure.Rules;
using FinanceTracker.Infrastructure.SavingsGoals;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Budget = FinanceTracker.Contracts.Budgets.Budget;
using BudgetMove = FinanceTracker.Contracts.Budgets.BudgetMove;
using ContractSavingsGoal = FinanceTracker.Contracts.SavingsGoals.SavingsGoal;
using DomainBudget = FinanceTracker.Domain.Budgeting.Budget;
using DomainBudgetMove = FinanceTracker.Domain.Budgeting.BudgetMove;
using DomainRolloverMode = FinanceTracker.Domain.Budgeting.RolloverMode;
using DomainSavingsGoal = FinanceTracker.Domain.SavingsGoals.SavingsGoal;

namespace FinanceTracker.Infrastructure.Budgets;

/// <inheritdoc cref="IBudgetsService"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IBudgetsService>]
public class BudgetsService : ServiceBase<BudgetsService>, IBudgetsService
{
    private readonly TimeProvider _timeProvider;
    private readonly ISavingsGoalsService _savingsGoalsService;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="savingsGoalsService">The user's savings goals, for what's saved for their one-off budgets.</param>
    public BudgetsService(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<BudgetsService> logger,
        TimeProvider timeProvider, ISavingsGoalsService savingsGoalsService)
        : base(currentUser, financeTrackerContextFactory, logger)
    {
        _timeProvider = timeProvider;
        _savingsGoalsService = savingsGoalsService;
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
    public async Task<BudgetMonthOverview> GetMonthAsync(int year, int month, CancellationToken cancellationToken)
    {
        BudgetMonth target = new(year, month);

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // Their own and those shared with them, in their own pay periods, Just me leaving out someone else's
        List<VisibleItem<DomainBudget>> visible = await VisibleAsync(context, cancellationToken);
        IReadOnlySet<Guid>? justMe = await HouseholdBelonging.JustMeAsync(context, UserId, cancellationToken);

        List<VisibleItem<DomainBudget>> inView = visible
            .Where(x => justMe is null || HouseholdBelonging.KeepsInJustMe(x.Item, justMe, x.IsOwn))
            .ToList();

        // One-off budgets have no months, they only keep what they count out of these when asked to
        List<VisibleItem<DomainBudget>> running = inView
            .Where(x => !x.Item.IsOneOff && x.Item.FirstMonth <= target)
            .ToList();

        OneOffBudgetKeepOut keepOut = new(inView.Select(static x => x.Item));

        Dictionary<Guid, BudgetSharing> sharing = await SharingAsync(context, running, cancellationToken);

        TimeZoneInfo timeZone = _timeProvider.LocalTimeZone;
        DateOnly today = _timeProvider.Today;
        PayCalendar calendar = await PayCalendars.ForUserAsync(context, UserId, today, cancellationToken);

        Dictionary<Guid, BudgetSpending> spending =
            await SpendingAsync(context, running, sharing, budgets => DaysNeeded(budgets, target, calendar),
                cancellationToken);

        // Every move to or from them, whoever made it and wherever it went, as each is part of what a budget has
        List<DomainBudgetMove> moves =
            await MovesOfAsync(context, running.Select(static x => x.Item.Id).ToList(), cancellationToken);

        List<BudgetStatus> statuses = running
            .Select(x => BudgetMapper.ToContract(x.Item,
                BudgetCalculator.ForMonth(x.Item, spending[x.Item.Id].Transactions, target, timeZone, today,
                    calendar, spending[x.Item.Id].ShownCopies, moves, keepOut)!,
                sharing[x.Item.Id]))
            .OrderBy(static x => x.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        // What's left unbudgeted is theirs, from their own spending and budgets, one-off budgets covering what they
        // count. It's only the month's, so no budget is passed to reach further back
        List<DomainBudget> own = inView
            .Where(x => x.IsOwn && (x.Item.IsOneOff || x.Item.FirstMonth <= target))
            .Select(static x => x.Item)
            .ToList();

        List<BankTransaction> ownSpending =
            await LoadTransactionsAsync(context, OwnTransactions(context), DaysNeeded([], target, calendar),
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
            Moves = await MovesToContractAsync(context, movesThisMonth, visible, target, isCurrent,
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
    public async Task<List<OneOffBudgetStatus>> GetOneOffStatusesAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        IReadOnlySet<Guid>? justMe = await HouseholdBelonging.JustMeAsync(context, UserId, cancellationToken);

        List<VisibleItem<DomainBudget>> oneOffs = (await VisibleAsync(context, cancellationToken))
            .Where(static x => x.Item.IsOneOff)
            .Where(x => justMe is null || HouseholdBelonging.KeepsInJustMe(x.Item, justMe, x.IsOwn))
            .ToList();

        TimeZoneInfo timeZone = _timeProvider.LocalTimeZone;
        DateOnly today = _timeProvider.Today;
        Dictionary<Guid, BudgetSharing> sharing = await SharingAsync(context, oneOffs, cancellationToken);

        Dictionary<Guid, BudgetSpending> spending =
            await SpendingAsync(context, oneOffs, sharing, budgets => DaysCounted(budgets, today), cancellationToken);

        Dictionary<Guid, ContractSavingsGoal> goals = await GoalsForAsync(oneOffs, cancellationToken);
        List<OneOffBudgetStatus> statuses = [];

        foreach (VisibleItem<DomainBudget> oneOff in oneOffs)
        {
            BudgetSpending spent = spending[oneOff.Item.Id];

            OneOffBudgetResult result = BudgetCalculator.ForOneOff(oneOff.Item, spent.Transactions, timeZone, today,
                spent.ShownCopies);

            statuses.Add(BudgetMapper.ToContract(oneOff.Item, result, today, sharing[oneOff.Item.Id],
                GoalOf(oneOff, goals)));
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
        Dictionary<Guid, BudgetSharing> sharing = await SharingAsync(context, budgets, cancellationToken);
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

        Dictionary<Guid, string> labels = await AccountLabelsAsync(context, UserId, cancellationToken);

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
        Dictionary<Guid, BudgetSharing> sharing = await SharingAsync(context, [budget], cancellationToken);

        return BudgetMapper.ToContract(budget.Item, await CurrentMonthAsync(context, cancellationToken),
            sharing[id]);
    }

    /// <inheritdoc/>
    public async Task<Budget> AddBudgetAsync(SaveBudget budget, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        await EnsureTagsAreTheUsersAsync(context, budget.TagIds, cancellationToken);


        Dictionary<Guid, string> accounts = await AccountLabelsAsync(context, UserId, cancellationToken);

        if (budget.AccountIds.Exists(x => !accounts.ContainsKey(x)))
        {
            throw new DomainRuleException("A budget can only cover accounts the user sees.");
        }

        BudgetMonth currentMonth = await CurrentMonthAsync(context, cancellationToken);

        DomainBudget newBudget = NewBudget(budget, currentMonth);
        newBudget.CountTransfersOut(budget.CountsTransfersOut && budget.AccountIds.Count > 0);

        await HouseholdBelonging.BelongToAsync(context, newBudget, UserId, budget.BelongsToHouseholdMemberId,
            cancellationToken);

        await SaveUpForAsync(context, newBudget, budget, cancellationToken);

        context.Budgets.Add(newBudget);
        await SaveAsync(context, budget, cancellationToken);
        Logger.LogChanged(UserId, "created", "budget", newBudget.Id);

        BudgetSharing sharing = new(null, true, false, [], [], NamesOf(newBudget.AccountIds, accounts), []);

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
            IReadOnlySet<Guid> choices = await TagChoicesForAsync(context, visible, cancellationToken);
            IReadOnlySet<Guid> accountChoices = await AccountChoicesForAsync(context, visible, cancellationToken);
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
                await SaveUpForAsync(context, updated, budget, cancellationToken);
            }
            else
            {
                await AimGoalAsync(context, updated, cancellationToken);
            }
        }

        await SaveAsync(context, budget, cancellationToken);
        Logger.LogChanged(UserId, "updated", "budget", id);

        Dictionary<Guid, BudgetSharing> sharing =
            await SharingAsync(context, [visible with { Item = updated }], cancellationToken);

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

    /// <summary>
    /// Saves up for a one-off budget in the goal asked for, a new one named after it, or none. Nothing to do for a
    /// monthly one.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="budget">The user's own budget, its days and total already as asked for.</param>
    /// <param name="save">What was asked for.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="DomainRuleException">The goal already saves for another one-off budget still to start.
    /// </exception>
    private async Task SaveUpForAsync(FinanceTrackerContext context, DomainBudget budget, SaveBudget save,
        CancellationToken cancellationToken)
    {
        if (!budget.IsOneOff)
        {
            return;
        }

        DateOnly today = _timeProvider.Today;

        if (save.CreateSavingsGoal)
        {
            await SavingsGoalNames.EnsureFreeAsync(context, UserId, budget.Name, null, cancellationToken);
            DomainSavingsGoal created = NewGoalFor(budget, budget.OneOff, today);
            context.SavingsGoals.Add(created);
            budget.LinkSavingsGoal(created, today);

            return;
        }

        if (save.SavingsGoalId is not { } goalId)
        {
            budget.UnlinkSavingsGoal();

            return;
        }

        DomainSavingsGoal goal = await context.SavingsGoals.OwnedBy(UserId)
            .SingleOrNotFoundAsync(x => x.Id == goalId, "savings goal", cancellationToken);

        // What's saved can only go towards one at a time, a goal is free again once its trip has started
        List<DomainBudget> savedForInIt = await context.Budgets.OwnedBy(UserId).AsNoTracking()
            .Where(x => x.SavingsGoalId == goalId && x.Id != budget.Id)
            .ToListAsync(cancellationToken);

        if (today < budget.OneOff.StartsOn && savedForInIt.Exists(x => today < x.OneOff!.StartsOn))
        {
            throw new DomainRuleException("This goal already saves for another one-off budget.");
        }

        budget.LinkSavingsGoal(goal, today);
    }

    /// <summary>
    /// The goal made to save up for <paramref name="budget"/>, named after it. What to put in it a month is its total
    /// over the months until it starts.
    /// </summary>
    /// <param name="budget">The budget.</param>
    /// <param name="oneOff">Its days and total.</param>
    /// <param name="today">Today where the user is.</param>
    private DomainSavingsGoal NewGoalFor(DomainBudget budget, OneOffBudgetDetails oneOff, DateOnly today)
    {
        decimal monthly = 0;

        if (today < oneOff.StartsOn)
        {
            monthly = YearlyCostCalculator.SetAside(oneOff.Total, 0, today, oneOff.StartsOn);
        }

        return new DomainSavingsGoal(UserId, budget.Name, 0, monthly, oneOff.Total, null);
    }

    /// <summary>
    /// Keeps the owner's goal aimed at a one-off budget's total and first day once someone it's shared with changes
    /// them.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="budget">The budget, already changed.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task AimGoalAsync(FinanceTrackerContext context, DomainBudget budget,
        CancellationToken cancellationToken)
    {
        if (budget.SavingsGoalId is not { } goalId)
        {
            return;
        }

        DomainSavingsGoal goal = await context.SavingsGoals.OwnedBy(budget.UserId)
            .SingleAsync(x => x.Id == goalId, cancellationToken);

        budget.LinkSavingsGoal(goal, _timeProvider.Today);
    }

    /// <summary>
    /// Saves, keeping the names of savings goals apart when one was made for the budget.
    /// </summary>
    /// <param name="context">The context to save.</param>
    /// <param name="save">What was asked for.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NameTakenException">A goal already has the budget's name.</exception>
    private static async Task SaveAsync(FinanceTrackerContext context, SaveBudget save,
        CancellationToken cancellationToken)
    {
        if (save.CreateSavingsGoal)
        {
            await NameCheck.SaveKeepingNamesApartAsync(context, NameTakenException.SavingsGoal, save.Name,
                cancellationToken);

            return;
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// The user's savings goals by id, none read when none of <paramref name="oneOffs"/> has one to show.
    /// </summary>
    /// <param name="oneOffs">The one-off budgets.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<Dictionary<Guid, ContractSavingsGoal>> GoalsForAsync(List<VisibleItem<DomainBudget>> oneOffs,
        CancellationToken cancellationToken)
    {
        if (!oneOffs.Exists(static x => x.IsOwn && x.Item.SavingsGoalId is not null))
        {
            return [];
        }

        return await _savingsGoalsService.GetSavingsGoalsAsync(cancellationToken)
            .ToDictionaryAsync(static x => x.Id, cancellationToken: cancellationToken);
    }

    /// <summary>
    /// The goal the user saves up for <paramref name="oneOff"/> in, null without one or when it's someone else's.
    /// </summary>
    /// <param name="oneOff">The one-off budget.</param>
    /// <param name="goals">The user's goals, by id.</param>
    private static ContractSavingsGoal? GoalOf(VisibleItem<DomainBudget> oneOff,
        Dictionary<Guid, ContractSavingsGoal> goals)
    {
        if (!oneOff.IsOwn || oneOff.Item.SavingsGoalId is not { } goalId)
        {
            return null;
        }

        return goals.GetValueOrDefault(goalId);
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<BudgetMove> GetMovesAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        List<VisibleItem<DomainBudget>> visible = await VisibleAsync(context, cancellationToken);
        List<Guid> own = visible.Where(static x => x.IsOwn).Select(static x => x.Item.Id).ToList();

        List<DomainBudgetMove> moves = (await MovesOfAsync(context, own, cancellationToken))
            .OrderByDescending(static x => x.Created)
            .ToList();

        BudgetMonth currentMonth = await CurrentMonthAsync(context, cancellationToken);

        foreach (BudgetMove move in await MovesToContractAsync(context, moves, visible, currentMonth,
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
        VisibleItem<DomainBudget> from = ChangeableIn(visible, move.FromBudgetId);
        VisibleItem<DomainBudget> to = ChangeableIn(visible, move.ToBudgetId);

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

        List<BudgetMove> moved = await MovesToContractAsync(context, [added], visible, currentMonth,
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

        if (move is null || !CanUndo(move, visible.ToDictionary(static x => x.Item.Id), currentMonth, isCurrent: true))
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
    /// The name a move gives a budget the user can't see.
    /// </summary>
    internal const string HiddenBudgetName = "Another budget";

    /// <summary>
    /// Every move to or from <paramref name="budgetIds"/>, whoever made it.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="budgetIds">The budgets.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static Task<List<DomainBudgetMove>> MovesOfAsync(FinanceTrackerContext context, List<Guid> budgetIds,
        CancellationToken cancellationToken) =>
        context.BudgetMoves.AsNoTracking()
            .Where(x => budgetIds.Contains(x.FromBudgetId) || budgetIds.Contains(x.ToBudgetId))
            .ToListAsync(cancellationToken);

    /// <summary>
    /// <paramref name="moves"/> as the user sees them, in the order given. A budget they can't see is named as
    /// <see cref="HiddenBudgetName"/>, and someone else's move says whose.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="moves">The moves.</param>
    /// <param name="visible">Every budget the user sees.</param>
    /// <param name="currentMonth">The current month, the only one whose moves can be undone.</param>
    /// <param name="isCurrent">Whether the moves can be from the current month, false for an earlier or later
    /// one's.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<BudgetMove>> MovesToContractAsync(FinanceTrackerContext context,
        List<DomainBudgetMove> moves, List<VisibleItem<DomainBudget>> visible, BudgetMonth currentMonth,
        bool isCurrent, CancellationToken cancellationToken)
    {
        Dictionary<Guid, VisibleItem<DomainBudget>> byId = visible.ToDictionary(static x => x.Item.Id);
        List<Guid> others = moves.Select(static x => x.UserId).Where(x => x != UserId).Distinct().ToList();
        Dictionary<Guid, string> names = [];

        if (others.Count > 0)
        {
            names = (await context.Users.AsNoTracking()
                    .Where(x => others.Contains(x.Id))
                    .ToListAsync(cancellationToken))
                .ToDictionary(static x => x.Id, PersonNames.Full);
        }

        return moves.Select(x => new BudgetMove
            {
                Id = x.Id,
                Month = x.MonthStart,
                FromBudgetId = x.FromBudgetId,
                FromBudgetName = NameOf(byId, x.FromBudgetId),
                ToBudgetId = x.ToBudgetId,
                ToBudgetName = NameOf(byId, x.ToBudgetId),
                Amount = x.Amount,
                Note = x.Note,
                MovedAt = DateTime.SpecifyKind(x.Created, DateTimeKind.Utc),
                MovedBy = x.UserId == UserId ? null : names.GetValueOrDefault(x.UserId),
                CanUndo = CanUndo(x, byId, currentMonth, isCurrent)
            })
            .ToList();
    }

    /// <summary>
    /// What budget <paramref name="budgetId"/> is called, or <see cref="HiddenBudgetName"/> when the user can't see
    /// it.
    /// </summary>
    /// <param name="visible">Every budget the user sees, by id.</param>
    /// <param name="budgetId">The budget.</param>
    private static string NameOf(Dictionary<Guid, VisibleItem<DomainBudget>> visible, Guid budgetId)
    {
        if (visible.TryGetValue(budgetId, out VisibleItem<DomainBudget>? budget))
        {
            return budget.Item.Name;
        }

        return HiddenBudgetName;
    }

    /// <summary>
    /// Whether the user can undo <paramref name="move"/>. It's in the current month, and both its budgets are theirs to
    /// change.
    /// </summary>
    /// <param name="move">The move.</param>
    /// <param name="visible">Every budget the user sees, by id.</param>
    /// <param name="currentMonth">The current month.</param>
    /// <param name="isCurrent">Whether moves of the current month are being looked at at all.</param>
    private static bool CanUndo(DomainBudgetMove move, Dictionary<Guid, VisibleItem<DomainBudget>> visible,
        BudgetMonth currentMonth, bool isCurrent)
    {
        if (!isCurrent || move.Month != currentMonth)
        {
            return false;
        }

        return CanChange(visible, move.FromBudgetId) && CanChange(visible, move.ToBudgetId);
    }

    /// <summary>
    /// Whether budget <paramref name="budgetId"/> is one the user sees and can change.
    /// </summary>
    /// <param name="visible">Every budget the user sees, by id.</param>
    /// <param name="budgetId">The budget.</param>
    private static bool CanChange(Dictionary<Guid, VisibleItem<DomainBudget>> visible, Guid budgetId) =>
        visible.TryGetValue(budgetId, out VisibleItem<DomainBudget>? budget) && budget.CanChange;

    /// <summary>
    /// Budget <paramref name="budgetId"/> from <paramref name="visible"/>, when the user can change it.
    /// </summary>
    /// <param name="visible">Every budget the user sees.</param>
    /// <param name="budgetId">The budget.</param>
    /// <exception cref="NotFoundException">They can't see it, or can't change it.</exception>
    private static VisibleItem<DomainBudget> ChangeableIn(List<VisibleItem<DomainBudget>> visible, Guid budgetId)
    {
        VisibleItem<DomainBudget>? budget = visible.SingleOrDefault(x => x.Item.Id == budgetId);

        if (budget is null || !budget.CanChange)
        {
            throw new NotFoundException($"No budget {budgetId} the user can see or change was found.");
        }

        return budget;
    }

    /// <summary>
    /// <paramref name="source"/>'s transactions in any of <paramref name="days"/>, a day either side for time zones.
    /// Dates are encrypted, so this narrows by their day index. Only those in the app's currency, as limits are in it.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="source">Whose transactions, the budget's owner.</param>
    /// <param name="days">The days needed.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<List<BankTransaction>> LoadTransactionsAsync(FinanceTrackerContext context,
        IQueryable<BankTransaction> source, List<DaysToLoad> days, CancellationToken cancellationToken)
    {
        // The days either side can be in two ranges, so each transaction is kept once
        Dictionary<Guid, BankTransaction> transactions = [];

        foreach (DaysToLoad range in days)
        {
            DateTime from = range.Start.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddDays(-1);
            DateTime to = range.End.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddDays(2);

            List<BankTransaction> inRange = await source
                .WhereEncryptedDayBetween(x => x.OccurredAt, from, to, context)
                .AsNoTracking()
                .ToListAsync(cancellationToken);

            foreach (BankTransaction transaction in inRange)
            {
                transactions.TryAdd(transaction.Id, transaction);
            }
        }

        return
        [
            .. transactions.Values.Where(static x => AppCurrency.IsApps(x.Currency, CultureInfo.CurrentCulture))
        ];
    }

    /// <summary>
    /// The days monthly budgets need for <paramref name="target"/>, from the start of the earliest carrying budget's
    /// first period, see <see cref="FirstMonthNeeded"/>, to the end of the month's.
    /// </summary>
    /// <param name="running">The budgets running.</param>
    /// <param name="target">The month to work out.</param>
    /// <param name="calendar">The user's periods.</param>
    private static List<DaysToLoad> DaysNeeded(List<DomainBudget> running, BudgetMonth target, PayCalendar calendar)
    {
        BudgetMonth first = FirstMonthNeeded(running, target);
        DateOnly start = calendar.Named(first.Year, first.Month).Start;
        DateOnly end = calendar.Named(target.Year, target.Month).End;

        return [new DaysToLoad(start, end)];
    }

    /// <summary>
    /// The days <paramref name="oneOffs"/> count up to today, those that overlap joined, so the months between two
    /// trips aren't read.
    /// </summary>
    /// <param name="oneOffs">The one-off budgets.</param>
    /// <param name="today">Today where the user is.</param>
    private static List<DaysToLoad> DaysCounted(List<DomainBudget> oneOffs, DateOnly today)
    {
        List<DaysToLoad> days = [];

        foreach (OneOffBudgetDetails oneOff in oneOffs.Select(static x => x.OneOff!).OrderBy(static x => x.CountsFrom))
        {
            if (oneOff.CountsFrom > today)
            {
                continue;
            }

            DateOnly end = oneOff.EndsOn < today ? oneOff.EndsOn : today;

            if (days.Count == 0 || oneOff.CountsFrom > days[^1].End)
            {
                days.Add(new DaysToLoad(oneOff.CountsFrom, end));
                continue;
            }

            if (end > days[^1].End)
            {
                days[^1] = days[^1] with { End = end };
            }
        }

        return days;
    }

    /// <summary>
    /// The first month whose spending <paramref name="target"/> needs. A budget carrying what's left over needs every
    /// month from its first, one that starts afresh each month only <paramref name="target"/>, so years of history
    /// aren't read for it.
    /// </summary>
    /// <param name="running">The budgets running.</param>
    /// <param name="target">The month to work out.</param>
    private static BudgetMonth FirstMonthNeeded(List<DomainBudget> running, BudgetMonth target)
    {
        BudgetMonth first = target;

        foreach (DomainBudget budget in running)
        {
            if (budget.RolloverMode != DomainRolloverMode.None && budget.FirstMonth < first)
            {
                first = budget.FirstMonth;
            }
        }

        return first;
    }

    /// <summary>
    /// The user's own transactions.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    private IQueryable<BankTransaction> OwnTransactions(FinanceTrackerContext context) =>
        context.BankTransactions.OwnedBy(UserId);

    /// <summary>
    /// The transactions each of <paramref name="running"/> counts, by budget. The user's own for their own tag
    /// budget. A household budget's, or one covering accounts, from every account its owner sees, the same for whoever
    /// looks, so a joint account shared with them counts.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="running">The budgets to work out.</param>
    /// <param name="sharing">How each budget is shared.</param>
    /// <param name="daysFor">The days some of them need between them.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<Dictionary<Guid, BudgetSpending>> SpendingAsync(FinanceTrackerContext context,
        List<VisibleItem<DomainBudget>> running, Dictionary<Guid, BudgetSharing> sharing,
        Func<List<DomainBudget>, List<DaysToLoad>> daysFor, CancellationToken cancellationToken)
    {
        Dictionary<Guid, BudgetSpending> spending = [];

        List<DomainBudget> ownOnly = running
            .Where(x => CountsOwnSpendingOnly(x.Item, sharing[x.Item.Id]))
            .Select(static x => x.Item)
            .ToList();

        if (ownOnly.Count > 0)
        {
            List<BankTransaction> own = await LoadTransactionsAsync(context, OwnTransactions(context),
                daysFor(ownOnly), cancellationToken);

            foreach (DomainBudget budget in ownOnly)
            {
                spending[budget.Id] = new BudgetSpending(own, new Dictionary<Guid, Guid>());
            }
        }

        foreach (IGrouping<Guid, DomainBudget> owner in running

                     .Where(x => !CountsOwnSpendingOnly(x.Item, sharing[x.Item.Id]))
                     .Select(static x => x.Item)
                     .GroupBy(static x => x.UserId))
        {
            AccountsInView ownersView = await AccountScope.ResolveAllForAsync(context, owner.Key, cancellationToken);

            List<DomainBudget> budgets = owner.ToList();

            List<BankTransaction> inView = await LoadTransactionsAsync(context,
                context.BankTransactions.InView(ownersView), daysFor(budgets), cancellationToken);

            foreach (DomainBudget budget in budgets)
            {
                spending[budget.Id] = new BudgetSpending(inView, ownersView.FillingAccounts);
            }
        }

        return spending;
    }

    /// <summary>
    /// Whether <paramref name="budget"/> counts only its owner's own transactions, their own tag budget, unshared.
    /// </summary>
    /// <param name="budget">The budget.</param>
    /// <param name="sharing">How it's shared.</param>
    private static bool CountsOwnSpendingOnly(DomainBudget budget, BudgetSharing sharing) =>
        !sharing.IsHousehold && budget.AccountIds.Count == 0;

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

    /// <summary>
    /// How each of <paramref name="budgets"/> is shared, by budget, with the names of its accounts. Their own is a
    /// household budget once they share it, someone else's always is.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="budgets">The budgets.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<Dictionary<Guid, BudgetSharing>> SharingAsync(FinanceTrackerContext context,
        IReadOnlyCollection<VisibleItem<DomainBudget>> budgets, CancellationToken cancellationToken)
    {
        Dictionary<Guid, Dictionary<Guid, string>> labelsByOwner = [];
        Dictionary<Guid, BudgetSharing> sharing = [];

        foreach (VisibleItem<DomainBudget> budget in budgets)
        {
            Dictionary<Guid, string> accountNames =
                await AccountNamesAsync(context, budget.Item, labelsByOwner, cancellationToken);

            if (budget.IsOwn)
            {
                bool shared = await SharedChosenItems.IsSharedAsync(context, UserId, ShareItemType.Budget,
                    budget.Item.Id, cancellationToken);

                sharing[budget.Item.Id] = new BudgetSharing(null, true, shared, [], [], accountNames, []);
                continue;
            }

            List<Guid> tagIds = budget.Item.TagIds.ToList();

            Dictionary<Guid, string> tagNames = await context.CustomClassifications.AsNoTracking()
                .Where(x => tagIds.Contains(x.Id))
                .ToDictionaryAsync(static x => x.Id, static x => x.Tag, cancellationToken);

            Dictionary<Guid, string> choices = [];
            Dictionary<Guid, string> accountChoices = [];

            if (budget.CanChange)
            {
                choices = await TagChoicesAsync(context, budget.Item, cancellationToken);
                accountChoices = await AccountChoicesAsync(context, budget.Item, labelsByOwner, cancellationToken);
            }

            sharing[budget.Item.Id] = new BudgetSharing(budget.SharedBy, budget.CanChange, true, tagNames, choices,
                accountNames, accountChoices);
        }

        return sharing;
    }

    /// <summary>
    /// The names of <paramref name="budget"/>'s accounts its owner still sees, by id, as the user knows them. One they
    /// can't see is named as private. One that's been removed, or its owner no longer sees, has none.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="budget">The budget.</param>
    /// <param name="labelsByOwner">Each person's account labels looked up so far, by person.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<Dictionary<Guid, string>> AccountNamesAsync(FinanceTrackerContext context,
        DomainBudget budget, Dictionary<Guid, Dictionary<Guid, string>> labelsByOwner,
        CancellationToken cancellationToken)
    {
        if (budget.AccountIds.Count == 0)
        {
            return [];
        }

        Dictionary<Guid, string> owners =
            await LabelsOfAsync(context, budget.UserId, labelsByOwner, cancellationToken);

        Dictionary<Guid, string> users = await LabelsOfAsync(context, UserId, labelsByOwner, cancellationToken);

        Dictionary<Guid, string> names = [];

        foreach (Guid accountId in budget.AccountIds.Where(owners.ContainsKey))
        {
            names[accountId] = users.GetValueOrDefault(accountId, SharedRules.PrivateAccountName);
        }

        return names;
    }

    /// <summary>
    /// The accounts the user can have <paramref name="budget"/>, someone else's, cover, by id, those both they and its
    /// owner see, and those it already covers that its owner still sees. One they can't see is named as private.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="budget">The budget.</param>
    /// <param name="labelsByOwner">Each person's account labels looked up so far, by person.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<Dictionary<Guid, string>> AccountChoicesAsync(FinanceTrackerContext context,
        DomainBudget budget, Dictionary<Guid, Dictionary<Guid, string>> labelsByOwner,
        CancellationToken cancellationToken)
    {
        Dictionary<Guid, string> users = await LabelsOfAsync(context, UserId, labelsByOwner, cancellationToken);

        Dictionary<Guid, string> owners =
            await LabelsOfAsync(context, budget.UserId, labelsByOwner, cancellationToken);

        Dictionary<Guid, string> choices = users
            .Where(x => owners.ContainsKey(x.Key))
            .ToDictionary(static x => x.Key, static x => x.Value);

        foreach (Guid accountId in budget.AccountIds.Where(owners.ContainsKey))
        {
            choices.TryAdd(accountId, SharedRules.PrivateAccountName);
        }

        return choices;
    }

    /// <summary>
    /// The accounts the user may give <paramref name="visible"/>, see <see cref="DomainBudget.ReplaceCoverage"/>. Any
    /// they see for their own budget, or those they and its owner both see for someone else's. Those it already
    /// covers stay allowed, so a removed account doesn't stop it being saved.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="visible">The budget, as the user sees it.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<IReadOnlySet<Guid>> AccountChoicesForAsync(FinanceTrackerContext context,
        VisibleItem<DomainBudget> visible, CancellationToken cancellationToken)
    {
        HashSet<Guid> choices = [.. visible.Item.AccountIds];

        if (visible.IsOwn)
        {
            choices.UnionWith((await AccountLabelsAsync(context, UserId, cancellationToken)).Keys);

            return choices;
        }

        choices.UnionWith((await AccountChoicesAsync(context, visible.Item, [], cancellationToken)).Keys);

        return choices;
    }

    /// <summary>
    /// <paramref name="userId"/>'s account labels, looked up once per person.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">Whose accounts.</param>
    /// <param name="labelsByOwner">Each person's account labels looked up so far, by person.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<Dictionary<Guid, string>> LabelsOfAsync(FinanceTrackerContext context, Guid userId,
        Dictionary<Guid, Dictionary<Guid, string>> labelsByOwner, CancellationToken cancellationToken)
    {
        if (!labelsByOwner.TryGetValue(userId, out Dictionary<Guid, string>? labels))
        {
            labels = await AccountLabelsAsync(context, userId, cancellationToken);
            labelsByOwner[userId] = labels;
        }

        return labels;
    }

    /// <summary>
    /// Every account <paramref name="userId"/> sees, their own and those shared with them, by what they call it, e.g.
    /// <c>Joint · Jane Doe's</c> for someone else's.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">Whose accounts.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<Dictionary<Guid, string>> AccountLabelsAsync(FinanceTrackerContext context,
        Guid userId, CancellationToken cancellationToken)
    {
        AccountsInView view = await AccountScope.ResolveAllForAsync(context, userId, cancellationToken);

        return await view.LabelsAsync(context, cancellationToken);
    }

    /// <summary>
    /// The names of <paramref name="accountIds"/> among <paramref name="labels"/>, by id.
    /// </summary>
    /// <param name="accountIds">The accounts.</param>
    /// <param name="labels">What each account the user sees is called, by id.</param>
    private static Dictionary<Guid, string> NamesOf(IEnumerable<Guid> accountIds, Dictionary<Guid, string> labels) =>
        accountIds.Where(labels.ContainsKey).ToDictionary(static x => x, x => labels[x]);

    /// <summary>
    /// The tags the user can have <paramref name="budget"/>, someone else's, cover, its owner's tags shared with them,
    /// and those it already covers.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="budget">The budget.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<Dictionary<Guid, string>> TagChoicesAsync(FinanceTrackerContext context, DomainBudget budget,
        CancellationToken cancellationToken)
    {
        Guid ownerId = budget.UserId;
        List<Guid> onIt = budget.TagIds.ToList();

        IQueryable<Guid> shared = context.ChosenSharesWith(UserId, ShareItemType.Classification)
            .Select(static x => x.ItemId);

        return await context.CustomClassifications.AsNoTracking()
            .Where(x => x.UserId == ownerId && (onIt.Contains(x.Id) || shared.Contains(x.Id)))
            .ToDictionaryAsync(static x => x.Id, static x => x.Tag, cancellationToken);
    }

    /// <summary>
    /// The tags the user may give <paramref name="visible"/>. Their own for their own budget, or its owner's tags
    /// shared with them for someone else's, see <see cref="DomainBudget.ReplaceCoverage"/>.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="visible">The budget, as the user sees it.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<IReadOnlySet<Guid>> TagChoicesForAsync(FinanceTrackerContext context,
        VisibleItem<DomainBudget> visible, CancellationToken cancellationToken)
    {
        if (visible.IsOwn)
        {
            List<Guid> own = await context.CustomClassifications.OwnedBy(UserId).Select(static x => x.Id)
                .ToListAsync(cancellationToken);

            return own.ToHashSet();
        }

        Dictionary<Guid, string> shared = await TagChoicesAsync(context, visible.Item, cancellationToken);

        return shared.Keys.ToHashSet();
    }

    /// <param name="context">The context to work through.</param>
    /// <param name="tagIds">The tags.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="InvalidOperationException">A tag doesn't exist or isn't the user's.</exception>
    private async Task EnsureTagsAreTheUsersAsync(FinanceTrackerContext context, List<Guid> tagIds,
        CancellationToken cancellationToken)
    {
        List<Guid> distinct = tagIds.Distinct().ToList();

        int owned = await context.CustomClassifications.OwnedBy(UserId)
            .CountAsync(x => distinct.Contains(x.Id), cancellationToken);

        if (owned != distinct.Count)
        {
            throw new DomainRuleException("A budget can only cover the user's own tags.");
        }
    }
}
