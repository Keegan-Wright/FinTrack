using System.Runtime.CompilerServices;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Assets;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.OpenBanking.Transfers;
using FinanceTracker.Domain.PaydayAllocations;
using FinanceTracker.Domain.PayPeriods;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Assets;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Common.Persistence;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ContractBasis = FinanceTracker.Contracts.PaydayAllocations.AllocationBasis;
using ContractLineKind = FinanceTracker.Contracts.PaydayAllocations.AllocationLineKind;
using AllocationBasis = FinanceTracker.Domain.PaydayAllocations.AllocationBasis;
using AllocationLineKind = FinanceTracker.Domain.PaydayAllocations.AllocationLineKind;
using PayPeriod = FinanceTracker.Domain.PayPeriods.PayPeriod;

namespace FinanceTracker.Infrastructure.PaydayAllocations;

/// <inheritdoc cref="IPaydayAllocationService"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IPaydayAllocationService>]
public class PaydayAllocationService : ServiceBase<PaydayAllocationService>, IPaydayAllocationService
{
    private readonly TimeProvider _timeProvider;
    private readonly IAccountScope _accountScope;
    private readonly IBudgetsService _budgetsService;
    private readonly ISavingsGoalsService _savingsGoalsService;
    private readonly IDebtsService _debtsService;
    private readonly IBillsService _billsService;
    private readonly IYearlyCostsService _yearlyCostsService;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="accountScope">Which accounts the user can see.</param>
    /// <param name="budgetsService">Gives the budgets' months.</param>
    /// <param name="savingsGoalsService">Gives the savings goals.</param>
    /// <param name="debtsService">Gives the debts.</param>
    /// <param name="billsService">Gives the bills due.</param>
    /// <param name="yearlyCostsService">Gives what to put aside for yearly costs.</param>
    public PaydayAllocationService(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory,
        ILogger<PaydayAllocationService> logger, TimeProvider timeProvider, IAccountScope accountScope,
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
    public async Task<YourPaydayAllocation> GetAllocationAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        PaydayAllocation? allocation = await context.PaydayAllocations.OwnedBy(UserId).AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);
        if (allocation is null)
        {
            return await SuggestAsync(context, cancellationToken);
        }

        WorkedOutPayday worked =
            await Workings().WorkOutAsync(context, allocation, PaydayRecordUse.Read, cancellationToken);
        return await ToYourAsync(context, allocation, worked, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<PaydayAllocationChoices> GetChoicesAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        AccountsInView view = await _accountScope.ResolveAllAsync(context, cancellationToken);
        Dictionary<Guid, string> accountNames = await view.LabelsAsync(context, cancellationToken);

        List<Contracts.Budgets.Budget> budgets =
            await _budgetsService.GetBudgetsAsync(cancellationToken).ToListAsync(cancellationToken);

        List<Contracts.SavingsGoals.SavingsGoal> goals =
            await _savingsGoalsService.GetSavingsGoalsAsync(cancellationToken).ToListAsync(cancellationToken);

        List<Contracts.Debts.Debt> debts =
            await _debtsService.GetDebtsAsync(cancellationToken).ToListAsync(cancellationToken);

        List<VisibleItem<Asset>> assets = await ChangeableAssetsAsync(context, cancellationToken);

        return new PaydayAllocationChoices
        {
            Accounts = ByName(accountNames.Select(static x => new PaydayAllocationChoice { Id = x.Key, Name = x.Value })),
            Budgets = ByName(budgets.Select(static x => new PaydayAllocationChoice
                { Id = x.Id, Name = x.Name, AccountId = PaydayAllocationSuggestion.OnlyAccount(x) })),
            SavingsGoals = ByName(goals.Select(static x => new PaydayAllocationChoice
                { Id = x.Id, Name = x.Name, AccountId = x.AccountId })),
            Debts = ByName(debts.Select(static x => new PaydayAllocationChoice
                { Id = x.Id, Name = x.Name, AccountId = x.AccountId })),
            Assets = ByName(assets.Select(static x => new PaydayAllocationChoice
                { Id = x.Item.Id, Name = x.Item.Name }))
        };
    }

    /// <inheritdoc/>
    public async Task<YourPaydayAllocation> SaveAllocationAsync(SavePaydayAllocation allocation,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(allocation);

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        PaydayAllocation? saved = await context.PaydayAllocations.OwnedBy(UserId)
            .SingleOrDefaultAsync(cancellationToken);
        await EnsureTheUserSeesAsync(context, allocation, saved, cancellationToken);
        List<AllocationLine> lines = [.. allocation.Lines.Select(PaydayAllocationMapper.ToDomain)];

        if (saved is null)
        {
            saved = new PaydayAllocation(UserId, allocation.AccountId, (AllocationBasis)allocation.Basis,
                allocation.FixedAmount, allocation.FromAccountId);
            context.PaydayAllocations.Add(saved);
        }
        else
        {
            saved.ChangeSource(allocation.AccountId, (AllocationBasis)allocation.Basis, allocation.FixedAmount,
                allocation.FromAccountId);
        }

        saved.ReplaceLines(lines);

        // This payday's record follows, so a line whose money moved somewhere else starts again
        WorkedOutPayday worked =
            await Workings().WorkOutAsync(context, saved, PaydayRecordUse.Track, cancellationToken);

        await context.SaveChangesAsync(cancellationToken);

        Logger.LogChangedTheir(UserId, "saved", "payday allocation");

        return await ToYourAsync(context, saved, worked, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<bool> DeleteAllocationAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        PaydayAllocation? allocation = await context.PaydayAllocations.OwnedBy(UserId)
            .SingleOrDefaultAsync(cancellationToken);
        if (allocation is null)
        {
            return false;
        }

        context.PaydayAllocations.Remove(allocation);

        context.PaydayAllocationMonths.RemoveRange(
            await context.PaydayAllocationMonths.OwnedBy(UserId).ToListAsync(cancellationToken));

        await context.SaveChangesAsync(cancellationToken);

        Logger.LogChangedTheir(UserId, "deleted", "payday allocation");

        return true;
    }

    /// <inheritdoc/>
    public Task<YourPaydayAllocation> TickLineAsync(Guid lineId, TickPaydayLine tick,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tick);

        return ChangePaydayAsync(lineId, "ticked a line of", (allocation, worked) =>
        {
            if (tick.IsDone)
            {
                worked.Month!.TickOff(lineId, _timeProvider.Today);
            }
            else
            {
                worked.Month!.Untick(lineId);
            }

            return worked;
        }, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<YourPaydayAllocation> ChangeLineAmountAsync(Guid lineId, ChangePaydayLineAmount change,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(change);

        return ChangePaydayAsync(lineId, "changed an amount of", (allocation, worked) =>
        {
            worked.Month!.ChangeAmountThisMonth(lineId, change.Amount);
            return PaydayAllocationWorkings.Rework(allocation, worked);
        }, cancellationToken);
    }

    /// <summary>
    /// A starting allocation for a user who hasn't set one up, see <see cref="PaydayAllocationSuggestion"/>. It's
    /// for the account their pay arrives in, and worked out for this payday once that's known.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<YourPaydayAllocation> SuggestAsync(FinanceTrackerContext context,
        CancellationToken cancellationToken)
    {
        AccountsInView view = await _accountScope.ResolveAllAsync(context, cancellationToken);
        PaySchedule? schedule = await context.PaySchedules.OwnedBy(UserId).AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);

        Guid? accountId = null;
        if (schedule is { IsOff: false } && view.Contains(schedule.AccountId))
        {
            accountId = schedule.AccountId;
        }

        List<Contracts.Budgets.Budget> budgets =
            await _budgetsService.GetBudgetsAsync(cancellationToken).ToListAsync(cancellationToken);
        List<Contracts.SavingsGoals.SavingsGoal> goals =
            await _savingsGoalsService.GetSavingsGoalsAsync(cancellationToken).ToListAsync(cancellationToken);

        List<Contracts.Debts.Debt> debts =
            await _debtsService.GetDebtsAsync(cancellationToken).ToListAsync(cancellationToken);

        List<Contracts.Budgets.OneOffBudgetStatus> oneOffs =
            await _budgetsService.GetOneOffStatusesAsync(cancellationToken);

        bool hasBills = await _billsService.GetBillsAsync(cancellationToken)
            .AnyAsync(static x => x.EndedOn is null, cancellationToken);

        List<AllocationLine> lines =
            PaydayAllocationSuggestion.Lines(accountId, budgets, goals, oneOffs, debts, hasBills, view.Contains);

        if (accountId is not { } account)
        {
            return new YourPaydayAllocation { Lines = [.. lines.Select(PaydayAllocationMapper.ToContract)] };
        }

        PaydayAllocation suggested = new(UserId, account, AllocationBasis.Pay, fixedAmount: null);
        suggested.ReplaceLines(lines);

        WorkedOutPayday worked =
            await Workings().WorkOutAsync(context, suggested, PaydayRecordUse.None, cancellationToken);

        return await ToYourAsync(context, suggested, worked, cancellationToken);
    }

    /// <summary>
    /// The name of the account an allocation's money is moved in from, empty when there's none or it's gone.
    /// </summary>
    /// <param name="allocation">The allocation.</param>
    /// <param name="accountNames">The accounts the user sees by name.</param>
    private static string FromAccountName(PaydayAllocation allocation, Dictionary<Guid, string> accountNames)
    {
        if (allocation.FromAccountId is not { } from)
        {
            return string.Empty;
        }

        return accountNames.GetValueOrDefault(from, string.Empty);
    }

    /// <summary>
    /// <paramref name="choices"/> by name.
    /// </summary>
    /// <param name="choices">The choices.</param>
    private static List<PaydayAllocationChoice> ByName(IEnumerable<PaydayAllocationChoice> choices) =>
        [.. choices.OrderBy(static x => x.Name, StringComparer.CurrentCultureIgnoreCase)];

    /// <summary>
    /// Checks the account, every destination account and every line's budget, goal or debt is one the user sees. A
    /// line can keep a budget, goal or debt it was already saved with that has since gone, so the others can still be
    /// changed and that line removed.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="allocation">The allocation being saved.</param>
    /// <param name="saved">The allocation as saved before, null for a first save.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NotFoundException">One isn't.</exception>
    private async Task EnsureTheUserSeesAsync(FinanceTrackerContext context, SavePaydayAllocation allocation,
        PaydayAllocation? saved, CancellationToken cancellationToken)
    {
        AccountsInView view = await _accountScope.ResolveAllAsync(context, cancellationToken);
        if (!view.Contains(allocation.AccountId))
        {
            throw new NotFoundException("You have no account with that id");
        }

        if (allocation.FromAccountId is { } from && !view.Contains(from))
        {
            throw new NotFoundException("You have no account with that id to move money in from");
        }

        foreach (PaydayAllocationLine line in allocation.Lines)
        {
            if (line.DestinationAccountId is { } destination && !view.Contains(destination))
            {
                throw new NotFoundException("You have no account with that id to move money to");
            }
        }

        HashSet<Guid> alreadySaved = SavedTargets(saved);

        await EnsureTargetsAsync(allocation.Lines, alreadySaved, ContractLineKind.Budget, "budget",
            () => _budgetsService.GetBudgetsAsync(cancellationToken).Select(static x => x.Id), cancellationToken);

        await EnsureTargetsAsync(allocation.Lines, alreadySaved, ContractLineKind.SavingsGoal, "savings goal",
            () => _savingsGoalsService.GetSavingsGoalsAsync(cancellationToken).Select(static x => x.Id),
            cancellationToken);

        await EnsureTargetsAsync(allocation.Lines, alreadySaved, ContractLineKind.Debt, "debt",
            () => _debtsService.GetDebtsAsync(cancellationToken).Select(static x => x.Id), cancellationToken);

        // Its value moves with each payday's line, so only an asset they can change
        await EnsureTargetsAsync(allocation.Lines, alreadySaved, ContractLineKind.Elsewhere, "asset you can change",
            () => ChangeableAssetIdsAsync(context, cancellationToken), cancellationToken);
    }

    /// <summary>
    /// The assets the user can change, their own and those shared with them with changes allowed, which a line
    /// going elsewhere can pay into.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<VisibleItem<Asset>>> ChangeableAssetsAsync(FinanceTrackerContext context,
        CancellationToken cancellationToken)
    {
        List<VisibleItem<Asset>> assets = await SharedAssets.ForAsync(context, UserId, justMe: false,
            cancellationToken);
        return [.. assets.Where(static x => x.CanChange)];
    }

    /// <summary>
    /// The ids of <see cref="ChangeableAssetsAsync"/>.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async IAsyncEnumerable<Guid> ChangeableAssetIdsAsync(FinanceTrackerContext context,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        foreach (VisibleItem<Asset> asset in await ChangeableAssetsAsync(context, cancellationToken))
        {
            yield return asset.Item.Id;
        }
    }

    /// <summary>
    /// The budgets, goals, debts and assets the allocation's lines were saved with, none for a first save.
    /// </summary>
    /// <param name="saved">The allocation as saved before, null for none.</param>
    private static HashSet<Guid> SavedTargets(PaydayAllocation? saved)
    {
        if (saved is null)
        {
            return [];
        }

        return [.. saved.Lines.Where(static x => x.TargetId is not null).Select(static x => x.TargetId!.Value)];
    }

    /// <summary>
    /// Checks every line of <paramref name="kind"/> is for one of the user's, or one it was already saved with, only
    /// reading them when there's a line for another.
    /// </summary>
    /// <param name="lines">The lines being saved.</param>
    /// <param name="alreadySaved">The budgets, goals and debts the lines were saved with before, kept even once gone.
    /// </param>
    /// <param name="kind">The kind of line to check.</param>
    /// <param name="what">What the kind is for, for the message.</param>
    /// <param name="visibleIds">The ids of those the user sees.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NotFoundException">A line is for one they don't see.</exception>
    private static async Task EnsureTargetsAsync(List<PaydayAllocationLine> lines, HashSet<Guid> alreadySaved,
        ContractLineKind kind, string what, Func<IAsyncEnumerable<Guid>> visibleIds,
        CancellationToken cancellationToken)
    {
        List<Guid> wanted = [.. lines.Where(x => x.Kind == kind && x.TargetId is not null)
            .Select(static x => x.TargetId!.Value)
            .Where(x => !alreadySaved.Contains(x))];
        if (wanted.Count == 0)
        {
            return;
        }

        HashSet<Guid> visible = await visibleIds().ToHashSetAsync(cancellationToken: cancellationToken);
        if (!wanted.All(visible.Contains))
        {
            throw new NotFoundException($"You have no {what} with that id");
        }
    }

    /// <summary>
    /// Changes one line of this payday's record and saves it.
    /// </summary>
    /// <param name="lineId">The line.</param>
    /// <param name="what">What was done, for the log.</param>
    /// <param name="change">Makes the change, giving back the payday as it now works out.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NotFoundException">There's no allocation set up, or it has no such line.</exception>
    private async Task<YourPaydayAllocation> ChangePaydayAsync(Guid lineId, string what,
        Func<PaydayAllocation, WorkedOutPayday, WorkedOutPayday> change, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        PaydayAllocation? allocation = await context.PaydayAllocations.OwnedBy(UserId).AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);

        if (allocation is null)
        {
            throw new NotFoundException("You have no payday allocation set up");
        }

        WorkedOutPayday worked =
            await Workings().WorkOutAsync(context, allocation, PaydayRecordUse.Track, cancellationToken);

        if (!worked.Month!.Lines.Any(x => x.LineId == lineId))
        {
            throw new NotFoundException("Your payday allocation has no line with that id");
        }

        worked = change(allocation, worked);

        await context.SaveChangesAsync(cancellationToken);

        Logger.LogChangedTheir(UserId, what, "payday allocation");

        return await ToYourAsync(context, allocation, worked, cancellationToken);
    }

    /// <summary>
    /// The user's allocation, or the one suggested, as the API sends it, worked out for this payday.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="allocation">The allocation.</param>
    /// <param name="worked">It worked out for this payday.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<YourPaydayAllocation> ToYourAsync(FinanceTrackerContext context, PaydayAllocation allocation,
        WorkedOutPayday worked, CancellationToken cancellationToken)
    {
        AccountsInView view = await _accountScope.ResolveAllAsync(context, cancellationToken);
        Dictionary<Guid, string> accountNames = await view.LabelsAsync(context, cancellationToken);
        PaydayAllocationMonth? month = worked.Month;

        return new YourPaydayAllocation
        {
            IsSetUp = month is not null,
            AccountId = allocation.AccountId,
            AccountName = accountNames.GetValueOrDefault(allocation.AccountId, string.Empty),
            IsAccountMissing = !view.Contains(allocation.AccountId),
            Basis = (ContractBasis)allocation.Basis,
            FixedAmount = allocation.FixedAmount,
            FromAccountId = allocation.FromAccountId,
            FromAccountName = FromAccountName(allocation, accountNames),
            Lines = [.. allocation.Lines.Select(PaydayAllocationMapper.ToContract)],
            Payday = new AllocatedPayday
            {
                PayDay = worked.Period.Start,
                NextPayDay = worked.Period.End.AddDays(1),
                Amount = worked.Amount.Amount,
                IsExpected = worked.Amount.IsExpected,
                Lines = [.. worked.Result.Lines.Select(x => PaydayAllocationMapper.ToContract(x, accountNames, month))],
                Left = worked.Result.Left,
                ShortBy = worked.Result.ShortBy,
                IsDone = month is { IsDone: true }
            }
        };
    }

    /// <summary>
    /// The workings for the user's allocations.
    /// </summary>
    private PaydayAllocationWorkings Workings() => new(UserId, _timeProvider, _budgetsService, _savingsGoalsService,
        _debtsService, _billsService, _yearlyCostsService);
}
