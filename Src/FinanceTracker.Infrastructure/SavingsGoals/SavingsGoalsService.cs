using System.Runtime.CompilerServices;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Contracts.SavingsGoals;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Balances;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.SavingsGoals;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Common.Persistence;
using FinanceTracker.Infrastructure.NetWorth;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using DomainSavingsGoal = FinanceTracker.Domain.SavingsGoals.SavingsGoal;
using DomainSavingsGoalSource = FinanceTracker.Domain.SavingsGoals.SavingsGoalSource;
using SavingsGoal = FinanceTracker.Contracts.SavingsGoals.SavingsGoal;

namespace FinanceTracker.Infrastructure.SavingsGoals;

/// <inheritdoc cref="ISavingsGoalsService"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<ISavingsGoalsService>]
public class SavingsGoalsService : ServiceBase<SavingsGoalsService>, ISavingsGoalsService
{
    private readonly TimeProvider _timeProvider;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">The clock.</param>
    public SavingsGoalsService(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<SavingsGoalsService> logger,
        TimeProvider timeProvider) : base(currentUser, financeTrackerContextFactory, logger)
    {
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<SavingsGoal> GetSavingsGoalsAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // Their own and those shared with them. Names are encrypted, so they're ordered once decrypted
        List<VisibleItem<DomainSavingsGoal>> goals = await VisibleAsync(context, cancellationToken);

        List<SavingsGoal> mapped = await ToContractsAsync(context, goals, cancellationToken);

        foreach (SavingsGoal goal in mapped.OrderBy(static x => x.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            yield return goal;
        }
    }

    /// <inheritdoc/>
    public async Task<SavingsGoal> GetSavingsGoalAsync(Guid id, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        VisibleItem<DomainSavingsGoal> goal = await VisibleAsync(context, id, mustChange: false, cancellationToken);

        return (await ToContractsAsync(context, [goal], cancellationToken)).Single();
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<SavingsGoalAccount> GetSavingsAccountsAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // An account's kind is encrypted, so cards are left out once they're read
        List<BankAccount> accounts = (await context.BankAccounts.OwnedBy(UserId).AsNoTracking()
                .ToListAsync(cancellationToken))
            .Where(static x => x.Kind != BankAccountKind.Card)
            .ToList();

        Dictionary<Guid, Guid> backing = await context.SavingsGoals.OwnedBy(UserId)
            .Where(static x => x.AccountId != null)
            .ToDictionaryAsync(static x => x.AccountId!.Value, static x => x.Id, cancellationToken);

        foreach (BankAccount account in accounts.OrderBy(static x => x.DisplayName, StringComparer.CurrentCulture))
        {
            yield return new SavingsGoalAccount
            {
                AccountId = account.Id,
                Name = account.DisplayName,
                GoalId = backing.TryGetValue(account.Id, out Guid goalId) ? goalId : null
            };
        }
    }

    /// <inheritdoc/>
    public async Task<List<BalancePoint>> GetSavingsGoalHistoryAsync(Guid id, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // Its owner's, whoever's looking, so it's the same for both
        DomainSavingsGoal goal = (await VisibleAsync(context, id, mustChange: false, cancellationToken)).Item;

        if (goal is { Source: DomainSavingsGoalSource.Account, AccountId: { } accountId })
        {
            List<BalanceSnapshot> balances = await context.BalanceSnapshots.OwnedBy(goal.UserId).AsNoTracking()
                .Where(x => x.AccountId == accountId)
                .OrderBy(static x => x.Date)
                .ToListAsync(cancellationToken);

            return balances.Select(NetWorthService.ToPoint).ToList();
        }

        if (goal.Source != DomainSavingsGoalSource.Tags)
        {
            return [];
        }

        List<BankTransaction> transactions = await context.BankTransactions.OwnedBy(goal.UserId).AsNoTracking()
            .ToListAsync(cancellationToken);

        return SavingsGoalCalculator.History(goal, transactions, _timeProvider.LocalTimeZone, _timeProvider.Today)
            .Select(static x => new BalancePoint { Date = x.Date, Amount = x.Saved })
            .ToList();
    }

    /// <inheritdoc/>
    public async Task<SavingsGoal> AddSavingsGoalAsync(SaveSavingsGoal goal, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        await EnsureSourceIsTheUsersAsync(context, null, goal, cancellationToken);
        await SavingsGoalNames.EnsureFreeAsync(context, UserId, goal.Name, null, cancellationToken);

        DomainSavingsGoal added = new(UserId, goal.Name, goal.Saved, goal.MonthlyContribution, goal.Target,
            goal.TargetDate);

        Track(added, goal);

        await HouseholdBelonging.BelongToAsync(context, added, UserId, goal.BelongsToHouseholdMemberId,
            cancellationToken);

        context.SavingsGoals.Add(added);

        await NameCheck.SaveKeepingNamesApartAsync(context, NameTakenException.SavingsGoal, goal.Name,
            cancellationToken);

        Logger.LogChanged(UserId, "created", "savings goal", added.Id);

        return (await ToContractsAsync(context, [new VisibleItem<DomainSavingsGoal>(added, null, true)],
            cancellationToken)).Single();
    }

    /// <inheritdoc/>
    public async Task<SavingsGoal> UpdateSavingsGoalAsync(Guid id, SaveSavingsGoal goal,
        CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // Their own, or one shared with them with changes allowed, which keeps tracking what its owner chose
        VisibleItem<DomainSavingsGoal> visible = await VisibleAsync(context, id, mustChange: true, cancellationToken);
        DomainSavingsGoal updated = await context.SavingsGoals.SingleAsync(x => x.Id == id, cancellationToken);
        context.RecordSharedChange(UserId, updated, SharedThing.SavingsGoal, SharedChange.Changed);

        if (visible.IsOwn)
        {
            await EnsureSourceIsTheUsersAsync(context, id, goal, cancellationToken);
        }

        updated.EnsureTrackingIsUnchangedFor(UserId, SavingsGoalMapper.ToDomain(goal.Source), goal.AccountId,
            goal.TagIds, goal.TrackedFrom, SavingsGoalMapper.ToDomain(goal.Direction));

        await SavingsGoalNames.EnsureFreeAsync(context, updated.UserId, goal.Name, id, cancellationToken);

        updated.Rename(goal.Name);
        updated.ChangeMonthlyContribution(goal.MonthlyContribution);
        updated.SetTarget(goal.Target, goal.TargetDate);

        await HouseholdBelonging.BelongToAsync(context, updated, UserId, goal.BelongsToHouseholdMemberId,
            cancellationToken);

        if (visible.IsOwn)
        {
            Track(updated, goal);
        }
        else if (updated.Source == DomainSavingsGoalSource.Manual)
        {
            updated.TrackManually(goal.Saved);
        }

        await NameCheck.SaveKeepingNamesApartAsync(context, NameTakenException.SavingsGoal, goal.Name,
            cancellationToken);

        Logger.LogChanged(UserId, "updated", "savings goal", id);

        return (await ToContractsAsync(context, [visible with { Item = updated }], cancellationToken)).Single();
    }

    /// <inheritdoc/>
    public async Task<bool> DeleteSavingsGoalAsync(Guid id, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        DomainSavingsGoal? savingsGoal = await context.SavingsGoals.OwnedBy(UserId)
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);

        if (savingsGoal == null)
        {
            return false;
        }

        // The goal is one of their foreign keys, which their integrity tags cover, so they're unlinked here and tagged
        // again rather than left to the database to clear
        List<Domain.Calendar.CalendarEvent> events = await context.CalendarEvents
            .Where(x => x.SavingsGoalId == id)
            .ToListAsync(cancellationToken);

        foreach (Domain.Calendar.CalendarEvent calendarEvent in events)
        {
            calendarEvent.UnlinkSavingsGoal();
        }

        List<Domain.Bills.Bill> bills = await context.Bills
            .Where(x => x.SavingsGoalId == id)
            .ToListAsync(cancellationToken);

        foreach (Domain.Bills.Bill bill in bills)
        {
            bill.UnlinkSavingsGoal();
        }

        List<Domain.Budgeting.Budget> budgets = await context.Budgets
            .Where(x => x.SavingsGoalId == id)
            .ToListAsync(cancellationToken);

        foreach (Domain.Budgeting.Budget budget in budgets)
        {
            budget.UnlinkSavingsGoal();
        }

        context.SavingsGoals.Remove(savingsGoal);
        await context.SaveChangesAsync(cancellationToken);
        Logger.LogChanged(UserId, "deleted", "savings goal", id);

        return true;
    }

    /// <summary>
    /// Has <paramref name="target"/> track what <paramref name="goal"/> says.
    /// </summary>
    /// <param name="target">The goal to change.</param>
    /// <param name="goal">What the user saved.</param>
    private static void Track(DomainSavingsGoal target, SaveSavingsGoal goal)
    {
        switch (SavingsGoalMapper.ToDomain(goal.Source))
        {
            case DomainSavingsGoalSource.Account:
                target.TrackAccount(goal.AccountId!.Value);
                break;
            case DomainSavingsGoalSource.Tags:
                target.TrackTags(goal.TagIds, goal.Saved, goal.TrackedFrom!.Value,
                    SavingsGoalMapper.ToDomain(goal.Direction));

                break;
            default:
                target.TrackManually(goal.Saved);
                break;
        }
    }

    /// <summary>
    /// Each goal with what it's saved. The backing account's balance, or its owner's tagged transactions since it
    /// started counting. The same for whoever's looking, though an account they can't see isn't named.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="goals">The goals.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<SavingsGoal>> ToContractsAsync(FinanceTrackerContext context,
        List<VisibleItem<DomainSavingsGoal>> goals, CancellationToken cancellationToken)
    {
        Dictionary<Guid, BankAccount> accounts = await LoadAccountsAsync(context, goals, cancellationToken);
        Dictionary<Guid, string> seenNames = await SeenAccountNamesAsync(context, cancellationToken);

        // The tags of someone else's, which are theirs
        List<Guid> othersTagIds = goals.Where(static x => !x.IsOwn).SelectMany(static x => x.Item.TagIds).ToList();

        Dictionary<Guid, string> othersTags = await context.CustomClassifications.AsNoTracking()
            .Where(x => othersTagIds.Contains(x.Id))
            .ToDictionaryAsync(static x => x.Id, static x => x.Tag, cancellationToken);

        TimeZoneInfo timeZone = _timeProvider.LocalTimeZone;
        DateOnly today = _timeProvider.Today;

        IReadOnlySet<Guid>? justMe = await HouseholdBelonging.JustMeAsync(context, UserId, cancellationToken);
        List<SavingsGoal> mapped = [];

        foreach (IGrouping<Guid, VisibleItem<DomainSavingsGoal>> owner in goals.GroupBy(static x => x.Item.UserId))
        {
            List<BankTransaction> transactions = await LoadTaggedTransactionsAsync(context, owner.Key,
                owner.Select(static x => x.Item).ToList(), cancellationToken);

            foreach ((DomainSavingsGoal goal, string? sharedBy, bool canChange) in owner)
            {
                BankAccount? account = goal.AccountId is { } accountId ? accounts.GetValueOrDefault(accountId) : null;

                SavingsGoalProgress progress = SavingsGoalCalculator.Progress(goal, account?.Balance?.Current,
                    transactions, timeZone, today);

                Dictionary<Guid, string> tagNames = sharedBy is null
                    ? []
                    : goal.TagIds.Where(othersTags.ContainsKey).ToDictionary(static x => x, x => othersTags[x]);

                bool isInView = justMe is null || HouseholdBelonging.KeepsInJustMe(goal, justMe, sharedBy is null);

                mapped.Add(SavingsGoalMapper.ToContract(goal, progress, AccountNameOf(goal, seenNames), sharedBy,
                    canChange, tagNames, isInView));
            }
        }

        return mapped;
    }

    /// <summary>
    /// The name of the account <paramref name="goal"/> tracks, private when the user can't see it, null when it tracks
    /// none.
    /// </summary>
    /// <param name="goal">The goal.</param>
    /// <param name="seenNames">The names of the accounts the user sees, by id.</param>
    private static string? AccountNameOf(DomainSavingsGoal goal, Dictionary<Guid, string> seenNames)
    {
        if (goal.AccountId is not { } accountId)
        {
            return null;
        }

        return seenNames.GetValueOrDefault(accountId, Rules.SharedRules.PrivateAccountName);
    }

    /// <summary>
    /// The names of the accounts the user sees, by id.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<Dictionary<Guid, string>> SeenAccountNamesAsync(FinanceTrackerContext context,
        CancellationToken cancellationToken)
    {
        AccountsInView all = await AccountScope.ResolveAllForAsync(context, UserId, cancellationToken);

        return await context.BankAccounts.InView(all).AsNoTracking()
            .ToDictionaryAsync(static x => x.Id, static x => x.DisplayName, cancellationToken);
    }

    /// <summary>
    /// The accounts the goals track, whoever's they are, for their balances.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="goals">The goals.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<Dictionary<Guid, BankAccount>> LoadAccountsAsync(FinanceTrackerContext context,
        List<VisibleItem<DomainSavingsGoal>> goals, CancellationToken cancellationToken)
    {
        List<Guid> accountIds = goals
            .Select(static x => x.Item.AccountId)
            .OfType<Guid>()
            .ToList();

        if (accountIds.Count == 0)
        {
            return [];
        }

        return await context.BankAccounts.AsNoTracking()
            .Where(x => accountIds.Contains(x.Id))
            .ToDictionaryAsync(static x => x.Id, cancellationToken);
    }

    /// <summary>
    /// <paramref name="ownerId"/>'s transactions from the earliest day one of their tag goals counts from, a day early
    /// for time zones. Dates are encrypted, so this narrows by their day index.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="ownerId">The owner.</param>
    /// <param name="goals">The goals.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<BankTransaction>> LoadTaggedTransactionsAsync(FinanceTrackerContext context,
        Guid ownerId, List<DomainSavingsGoal> goals, CancellationToken cancellationToken)
    {
        List<DateOnly> starts = goals
            .Where(static x => x.Source == DomainSavingsGoalSource.Tags && !x.CoversNothing)
            .Select(static x => x.TrackedFrom)
            .OfType<DateOnly>()
            .ToList();

        if (starts.Count == 0)
        {
            return [];
        }

        DateTime from = starts.Min().ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddDays(-1);
        DateTime to = _timeProvider.UtcNow.AddDays(1);

        return await context.BankTransactions.OwnedBy(ownerId)
            .WhereEncryptedDayBetween(x => x.OccurredAt, from, to, context)
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Every goal the user sees, their own and those shared with them.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<VisibleItem<DomainSavingsGoal>>> VisibleAsync(FinanceTrackerContext context,
        CancellationToken cancellationToken)
    {
        AccountsInView all = await AccountScope.ResolveAllForAsync(context, UserId, cancellationToken);

        return await SharedGoals.ForAsync(context, UserId, all, cancellationToken);
    }

    /// <summary>
    /// Goal <paramref name="id"/>, the user's own or one shared with them.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="id">Its id.</param>
    /// <param name="mustChange">Whether they must be allowed to change it.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="InvalidOperationException">They can't see it, or can't change it.</exception>
    private async Task<VisibleItem<DomainSavingsGoal>> VisibleAsync(FinanceTrackerContext context, Guid id,
        bool mustChange, CancellationToken cancellationToken)
    {
        VisibleItem<DomainSavingsGoal>? goal = (await VisibleAsync(context, cancellationToken))
            .SingleOrDefault(x => x.Item.Id == id);

        if (goal is null || (mustChange && !goal.CanChange))
        {
            throw new NotFoundException($"No savings goal {id} the user can see or change was found.");
        }

        return goal;
    }


    /// <param name="context">The context to work through.</param>
    /// <param name="goalId">The goal being changed, null for a new one.</param>
    /// <param name="goal">The goal.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="InvalidOperationException">The account isn't the user's, is a card or backs another goal, or a
    /// tag isn't the user's.</exception>
    private async Task EnsureSourceIsTheUsersAsync(FinanceTrackerContext context, Guid? goalId, SaveSavingsGoal goal,
        CancellationToken cancellationToken)
    {
        if (goal.Source == Contracts.SavingsGoals.SavingsGoalSource.Account)
        {
            await EnsureAccountIsFreeAsync(context, goalId, goal.AccountId!.Value, cancellationToken);
        }

        if (goal.Source == Contracts.SavingsGoals.SavingsGoalSource.Tags)
        {
            await EnsureTagsAreTheUsersAsync(context, goal.TagIds, cancellationToken);
        }
    }

    /// <summary>
    /// Checks the account is the user's, isn't a card and doesn't back another goal.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="goalId">The goal being changed, null for a new one.</param>
    /// <param name="accountId">The account.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task EnsureAccountIsFreeAsync(FinanceTrackerContext context, Guid? goalId, Guid accountId,
        CancellationToken cancellationToken)
    {
        BankAccount? account = await context.BankAccounts.OwnedBy(UserId).AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == accountId, cancellationToken);

        bool usable = account is not null && account.Kind != BankAccountKind.Card;

        if (!usable)
        {
            throw new DomainRuleException("A goal can only track one of the user's accounts that isn't a card.");
        }

        bool taken = await context.SavingsGoals.OwnedBy(UserId)
            .AnyAsync(x => x.AccountId == accountId && x.Id != goalId, cancellationToken);

        if (taken)
        {
            throw new DomainRuleException("That account already backs another goal.");
        }
    }

    /// <summary>
    /// Checks the tags are the user's.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="tagIds">The tags.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task EnsureTagsAreTheUsersAsync(FinanceTrackerContext context, List<Guid> tagIds,
        CancellationToken cancellationToken)
    {
        List<Guid> distinct = tagIds.Distinct().ToList();

        int owned = await context.CustomClassifications.OwnedBy(UserId)
            .CountAsync(x => distinct.Contains(x.Id), cancellationToken);

        if (owned != distinct.Count)
        {
            throw new DomainRuleException("A goal can only track the user's own tags.");
        }
    }
}
