using System.Runtime.CompilerServices;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Assets;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Transfers;
using FinanceTracker.Domain.PaydayAllocations;
using FinanceTracker.Domain.PayPeriods;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Assets;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.HouseholdMembers;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using AllocationBasis = FinanceTracker.Domain.PaydayAllocations.AllocationBasis;
using ContractBasis = FinanceTracker.Contracts.PaydayAllocations.AllocationBasis;
using ContractLineKind = FinanceTracker.Contracts.PaydayAllocations.AllocationLineKind;
using PayPeriod = FinanceTracker.Domain.PayPeriods.PayPeriod;
using PotSharing = FinanceTracker.Domain.PaydayAllocations.PotSharing;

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
        List<HouseholdEarner> people = await HouseholdEarners.ForAsync(context, UserId, view, cancellationToken);

        return new PaydayAllocationChoices
        {
            Accounts =
                ByName(accountNames.Select(static x => new PaydayAllocationChoice { Id = x.Key, Name = x.Value })),
            Budgets = ByName(budgets.Select(static x => new PaydayAllocationChoice
                { Id = x.Id, Name = x.Name, AccountId = PaydayAllocationSuggestion.OnlyAccount(x),
                    IsHousehold = x.IsHousehold })),
            SavingsGoals = ByName(goals.Select(static x => new PaydayAllocationChoice
                { Id = x.Id, Name = x.Name, AccountId = x.AccountId })),
            Debts = ByName(debts.Select(static x => new PaydayAllocationChoice
                { Id = x.Id, Name = x.Name, AccountId = x.AccountId })),
            Assets = ByName(assets.Select(static x => new PaydayAllocationChoice
                { Id = x.Item.Id, Name = x.Item.Name })),
            People =
            [
                .. people.Where(static x => x.HouseholdMemberId is not null).Select(static x => new PaydayPersonChoice
                {
                    MemberId = x.HouseholdMemberId!.Value, Name = x.Name ?? string.Empty, IsYou = x.IsYou,
                    Monthly = x.Monthly, AccountId = x.Pay?.AccountId
                })
            ]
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
            saved = Created(allocation);
            context.PaydayAllocations.Add(saved);
        }
        else
        {
            ChangeSource(saved, allocation);
        }

        saved.ShowToPayers(allocation.IsShownToPayers);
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

        return ChangeLineAsync(lineId, "ticked a line of", (allocation, worked) =>
        {
            if (worked.Household is not null)
            {
                throw new DomainRuleException("Tick off the transfer the line's part of instead");
            }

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

        return ChangeLineAsync(lineId, "changed an amount of", (allocation, worked) =>
        {
            worked.Month!.ChangeAmountThisMonth(lineId, change.Amount);
            return PaydayAllocationWorkings.Rework(allocation, worked);
        }, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<YourPaydayAllocation> TickTransferAsync(Guid transferId, TickPaydayLine tick,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tick);

        return await ChangePaydayAsync("ticked a transfer of",
            static month => month.Transfers.Select(static x => x.Id), transferId,
            "Your payday allocation has no transfer with that id", (allocation, worked) =>
            {
                worked.Month!.TickTransfer(transferId, tick.IsDone, _timeProvider.Today);

                return PaydayAllocationWorkings.Rework(allocation, worked);
            }, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<List<SharedPaydayAllocation>> GetSharedWithYouAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        List<UserLink> links = await context.UserLinks.AsNoTracking()
            .Where(x => (x.UserId == UserId || x.InviteeId == UserId) && x.Status == UserLinkStatus.Accepted)
            .ToListAsync(cancellationToken);

        List<Guid> linkedIds = [.. links.Select(x => x.OtherThan(UserId))];

        List<PaydayAllocation> allocations = await context.PaydayAllocations.AsNoTracking()
            .Where(x => linkedIds.Contains(x.UserId))
            .ToListAsync(cancellationToken);

        allocations.RemoveAll(static x => !x.IsShownToPayers);

        if (allocations.Count == 0)
        {
            return [];
        }

        // Who the user is in each of their households
        Dictionary<Guid, Guid> memberByOwner = await context.HouseholdMembers.AsNoTracking()
            .Where(x => linkedIds.Contains(x.UserId) && x.LinkedUserId == UserId)
            .ToDictionaryAsync(static x => x.UserId, static x => x.Id, cancellationToken);

        Dictionary<Guid, string> names =
            await SharedChosenItems.OwnerNamesAsync(context, linkedIds, cancellationToken);

        List<SharedPaydayAllocation> shared = [];

        foreach (PaydayAllocation allocation in allocations)
        {
            if (!memberByOwner.TryGetValue(allocation.UserId, out Guid you) ||
                allocation.Payers.All(x => x.MemberId != you))
            {
                continue;
            }

            PaydayAllocationMonth? month = await CurrentRecordAsync(context, allocation.UserId, cancellationToken);

            if (month is null)
            {
                continue;
            }

            List<Guid> accountIds =
            [
                allocation.AccountId,
                .. new[] { allocation.RestAccountId }.OfType<Guid>(),
                .. month.Transfers.SelectMany(static x => new[] { x.FromAccountId, x.ToAccountId }).OfType<Guid>(),
                .. month.Lines.Select(static x => x.DestinationAccountId).OfType<Guid>()
            ];

            Dictionary<Guid, PaydayAccountName> accounts =
                await AccountNamesAsync(context, accountIds, cancellationToken);

            shared.Add(new SharedPaydayAllocation
            {
                SharedBy = names.GetValueOrDefault(allocation.UserId, string.Empty),
                AccountName = accounts.GetValueOrDefault(allocation.AccountId)?.Name ?? string.Empty,
                RestAccountName = accounts.GetValueOrDefault(allocation.RestAccountId ?? Guid.Empty)?.Name ??
                                  string.Empty,
                Payday = PaydayAllocationMapper.ToShared(month, accounts, you)
            });
        }

        return [.. shared.OrderBy(static x => x.SharedBy, StringComparer.CurrentCultureIgnoreCase)];
    }

    /// <summary>
    /// <paramref name="ownerId"/>'s record of the payday today is in, null before it's first worked out.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="ownerId">Whose it is.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<PaydayAllocationMonth?> CurrentRecordAsync(FinanceTrackerContext context, Guid ownerId,
        CancellationToken cancellationToken)
    {
        List<PaydayAllocationMonth> months = await context.PaydayAllocationMonths.OwnedBy(ownerId).AsNoTracking()
            .ToListAsync(cancellationToken);

        DateOnly today = _timeProvider.Today;

        return months.Where(x => x.PayDay <= today && today < x.NextPayDay).MaxBy(static x => x.PayDay);
    }

    /// <summary>
    /// What <paramref name="accountIds"/> are called and the banks they're with, by account.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="accountIds">The accounts.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<Dictionary<Guid, PaydayAccountName>> AccountNamesAsync(FinanceTrackerContext context,
        List<Guid> accountIds, CancellationToken cancellationToken) =>
        await context.BankAccounts.AsNoTracking()
            .Where(x => accountIds.Contains(x.Id))
            .Join(context.BankConnections, static x => x.ConnectionId, static x => x.Id,
                static (account, connection) => new { account.Id, account.DisplayName, connection.Name })
            .ToDictionaryAsync(static x => x.Id, static x => new PaydayAccountName(x.DisplayName, x.Name),
                cancellationToken);

    /// <summary>
    /// A new allocation with where <paramref name="allocation"/>'s money comes from.
    /// </summary>
    /// <param name="allocation">The allocation being saved.</param>
    private PaydayAllocation Created(SavePaydayAllocation allocation)
    {
        if (allocation.Basis == ContractBasis.HouseholdPay)
        {
            return new PaydayAllocation(UserId, allocation.AccountId, SharingOf(allocation),
                allocation.Payers.Select(PaydayAllocationMapper.ToDomain), allocation.RestAccountId);
        }

        return new PaydayAllocation(UserId, allocation.AccountId, (AllocationBasis)allocation.Basis,
            allocation.FixedAmount, allocation.FromAccountId);
    }

    /// <summary>
    /// Changes where <paramref name="saved"/>'s money comes from.
    /// </summary>
    /// <param name="saved">The allocation as saved before.</param>
    /// <param name="allocation">The allocation being saved.</param>
    private static void ChangeSource(PaydayAllocation saved, SavePaydayAllocation allocation)
    {
        if (allocation.Basis == ContractBasis.HouseholdPay)
        {
            saved.ShareHouseholdPay(allocation.AccountId, SharingOf(allocation),
                allocation.Payers.Select(PaydayAllocationMapper.ToDomain), allocation.RestAccountId);

            return;
        }

        saved.ChangeSource(allocation.AccountId, (AllocationBasis)allocation.Basis, allocation.FixedAmount,
            allocation.FromAccountId);
    }

    /// <summary>
    /// How the household shares its costs, which the validator has made sure is there.
    /// </summary>
    /// <param name="allocation">The allocation being saved.</param>
    private static PotSharing SharingOf(SavePaydayAllocation allocation) =>
        (PotSharing)allocation.Sharing.GetValueOrDefault();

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
            await _budgetsService.GetOneOffStatusesAsync(ignoreView: true, cancellationToken);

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
    /// The name of an account an allocation may have, empty when there's none or it's gone.
    /// </summary>
    /// <param name="accountId">The account, null for none.</param>
    /// <param name="accountNames">The accounts the user sees by name.</param>
    private static string NameOf(Guid? accountId, Dictionary<Guid, string> accountNames)
    {
        if (accountId is not { } id)
        {
            return string.Empty;
        }

        return accountNames.GetValueOrDefault(id, string.Empty);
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

        if (allocation.RestAccountId is { } rest && !view.Contains(rest))
        {
            throw new NotFoundException("You have no account with that id to move the rest on to");
        }

        await EnsurePayersAsync(context, allocation, saved, view, cancellationToken);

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
    /// Checks everyone who pays in is in the user's household, and paid into an account the user sees or one already
    /// saved, as someone can stop sharing theirs.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="allocation">The allocation being saved.</param>
    /// <param name="saved">The allocation as saved before, null for a first save.</param>
    /// <param name="view">Every account the user sees.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NotFoundException">Someone isn't, or their account isn't.</exception>
    private async Task EnsurePayersAsync(FinanceTrackerContext context, SavePaydayAllocation allocation,
        PaydayAllocation? saved, AccountsInView view, CancellationToken cancellationToken)
    {
        if (allocation.Basis != ContractBasis.HouseholdPay)
        {
            return;
        }

        HashSet<Guid> members = await context.HouseholdMembers.OwnedBy(UserId).Select(static x => x.Id)
            .ToHashSetAsync(cancellationToken);

        if (!allocation.Payers.TrueForAll(x => members.Contains(x.MemberId)))
        {
            throw new NotFoundException("You have no household member with that id");
        }

        HashSet<Guid> alreadySaved = [.. (saved?.Payers ?? []).Select(static x => x.AccountId).OfType<Guid>()];

        if (allocation.Payers.Select(static x => x.AccountId).OfType<Guid>()
            .Any(x => !view.Contains(x) && !alreadySaved.Contains(x)))
        {
            throw new NotFoundException("You have no account with that id for someone to be paid into");
        }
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
    private Task<YourPaydayAllocation> ChangeLineAsync(Guid lineId, string what,
        Func<PaydayAllocation, WorkedOutPayday, WorkedOutPayday> change, CancellationToken cancellationToken) =>
        ChangePaydayAsync(what, static month => month.Lines.Select(static x => x.LineId), lineId,
            "Your payday allocation has no line with that id", change, cancellationToken);

    /// <summary>
    /// Changes one line or transfer of this payday's record and saves it.
    /// </summary>
    /// <param name="what">What was done, for the log.</param>
    /// <param name="ids">Gives the record's lines or transfers.</param>
    /// <param name="id">The line or transfer.</param>
    /// <param name="notThere">What's said when it isn't one of them.</param>
    /// <param name="change">Makes the change, giving back the payday as it now works out.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NotFoundException">There's no allocation set up, or it isn't in it.</exception>
    private async Task<YourPaydayAllocation> ChangePaydayAsync(string what,
        Func<PaydayAllocationMonth, IEnumerable<Guid>> ids, Guid id, string notThere,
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

        if (!ids(worked.Month!).Contains(id))
        {
            throw new NotFoundException(notThere);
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
        List<PaydayPerson> people = [];
        List<PaydayTransfer> transfers = [];

        if (worked.Household is { } household)
        {
            Dictionary<Guid, PaydayAccountName> accounts = await AccountNamesAsync(context, [.. accountNames.Keys],
                cancellationToken);

            // By what each is called to the user, e.g. saying whose it is
            accounts = accounts.ToDictionary(static x => x.Key,
                x => x.Value with { Name = accountNames.GetValueOrDefault(x.Key, x.Value.Name) });

            people = [.. household.Pot.Shares.Select(x => PaydayAllocationMapper.ToContract(x, household, accounts))];

            transfers =
            [
                .. household.Pot.Transfers.Select(x =>
                    PaydayAllocationMapper.ToContract(x, household.Pot, accounts, month))
            ];
        }

        return new YourPaydayAllocation
        {
            IsSetUp = month is not null,
            AccountId = allocation.AccountId,
            AccountName = accountNames.GetValueOrDefault(allocation.AccountId, string.Empty),
            IsAccountMissing = !view.Contains(allocation.AccountId),
            Basis = (ContractBasis)allocation.Basis,
            FixedAmount = allocation.FixedAmount,
            FromAccountId = allocation.FromAccountId,
            FromAccountName = NameOf(allocation.FromAccountId, accountNames),
            RestAccountId = allocation.RestAccountId,
            RestAccountName = NameOf(allocation.RestAccountId, accountNames),
            Sharing = (Contracts.PaydayAllocations.PotSharing?)allocation.Sharing,
            Payers = [.. allocation.Payers.Select(PaydayAllocationMapper.ToContract)],
            IsShownToPayers = allocation.IsShownToPayers,
            Lines = [.. allocation.Lines.Select(PaydayAllocationMapper.ToContract)],
            Payday = new AllocatedPayday
            {
                PayDay = worked.Period.Start,
                NextPayDay = worked.Period.End.AddDays(1),
                Amount = worked.Amount.Amount,
                IsExpected = worked.Amount.IsExpected,
                Lines = [.. worked.Result.Lines.Select(x => PaydayAllocationMapper.ToContract(x, accountNames, month))],
                People = people,
                Transfers = transfers,
                Left = worked.Result.Left,
                ShortBy = worked.Result.ShortBy,
                IsDone = month is { IsDone: true }
            }
        };
    }

    /// <summary>
    /// The workings for the user's allocations.
    /// </summary>
    private PaydayAllocationWorkings Workings() => new(UserId, _timeProvider, _accountScope, _budgetsService,
        _savingsGoalsService, _debtsService, _billsService, _yearlyCostsService);
}
