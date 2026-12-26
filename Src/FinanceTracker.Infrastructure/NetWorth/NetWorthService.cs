using System.Globalization;
using System.Runtime.CompilerServices;
using FinanceTracker.Contracts.Money;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.Debts;
using FinanceTracker.Domain.NetWorth;
using FinanceTracker.Domain.NetWorth.Projections;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Balances;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Assets;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using DomainProjectionSettings = FinanceTracker.Domain.NetWorth.Projections.ProjectionSettings;
using ProjectionSettings = FinanceTracker.Contracts.NetWorth.ProjectionSettings;

namespace FinanceTracker.Infrastructure.NetWorth;

/// <inheritdoc cref="INetWorthService"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<INetWorthService>]
public class NetWorthService : ServiceBase<NetWorthService>, INetWorthService
{
    private readonly TimeProvider _timeProvider;
    private readonly IAccountScope _accountScope;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="accountScope">Which accounts the user can see and change.</param>
    public NetWorthService(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<NetWorthService> logger,
        TimeProvider timeProvider, IAccountScope accountScope) : base(currentUser, financeTrackerContextFactory, logger)
    {
        _timeProvider = timeProvider;
        _accountScope = accountScope;
    }

    /// <inheritdoc/>
    public async Task<NetWorthHistory> GetNetWorthAsync(DateOnly? from, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        AccountsInView view = await _accountScope.ResolveAsync(context, cancellationToken);

        // Every day, as the changes this month and year need the days before the range too
        List<NetWorthSnapshot> own = await context.NetWorthSnapshots.OwnedBy(UserId).AsNoTracking()
            .OrderBy(static x => x.Date)
            .ToListAsync(cancellationToken);

        SharedDebtsOwed sharedDebts = await SharedDebtsOwed.LoadAsync(context, UserId, view,
            _timeProvider.LocalTimeZone, cancellationToken);

        List<NetWorthPoint> withShared = await WithSharedAccountsAsync(context, view, own, sharedDebts,
            cancellationToken);

        // Just me gives back the user's own debts that belong to someone else in their household
        OwnDebtsLeftOut leftOut = await OwnDebtsLeftOut.LoadAsync(context, UserId, view,
            _timeProvider.LocalTimeZone, cancellationToken);

        List<NetWorthPoint> ownDebtsInView = leftOut.GiveBack(withShared);

        // Their own, and those shared with them unless they chose Just me
        List<ValuedAsset> assets = await SharedAssets.ValuedForAsync(context, UserId, view.IsJustMe,
            _timeProvider.LocalTimeZone, cancellationToken);

        List<NetWorthPoint> history = NetWorthAssets.AddTo(ownDebtsInView, assets);

        if (history.Count == 0)
        {
            return new NetWorthHistory();
        }

        NetWorthPoint latest = history[^1];
        DateOnly today = _timeProvider.Today;

        List<NetWorthItem> breakdown = (await LinesAsync(context, view, sharedDebts, leftOut, assets, latest.Date,
                cancellationToken))
            .Select(static x => x.Item)
            .ToList();

        return new NetWorthHistory
        {
            Points = history.Where(x => from is null || x.Date >= from).ToList(),
            ChangeThisMonth = ChangeSince(history, latest, new DateOnly(today.Year, today.Month, 1)),
            ChangeThisYear = ChangeSince(history, latest, new DateOnly(today.Year, 1, 1)),
            Breakdown = breakdown.Where(static x => x.Currency is null).ToList(),
            InOtherCurrencies = breakdown.Where(static x => x.Currency is not null).ToList()
        };
    }

    /// <inheritdoc/>
    public async Task<NetWorthProjection> GetProjectionAsync(ProjectionWhatIf whatIf,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(whatIf);

        ArgumentOutOfRangeException.ThrowIfGreaterThan(Math.Abs(whatIf.ExtraMonthlySaving),
            ProjectionWhatIf.MostExtraSaving);

        ArgumentOutOfRangeException.ThrowIfGreaterThan(Math.Abs(whatIf.YearsLater), ProjectionWhatIf.MostYears);

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        DomainProjectionSettings settings =
            await ProjectionSettingsFor.UserAsync(context, UserId, addNew: false, cancellationToken);

        return await ProjectAsync(context, settings, whatIf, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<NetWorthProjection> SaveProjectionSettingsAsync(ProjectionSettings settings,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(settings);

        if (settings.BornIn > _timeProvider.Today)
        {
            throw new DomainRuleException("The month you were born can't be after today.");
        }

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        DomainProjectionSettings saved =
            await ProjectionSettingsFor.UserAsync(context, UserId, addNew: true, cancellationToken);

        saved.ChangeAges(settings.BornIn, settings.TargetAge);
        saved.ChangeGrowth(settings.Inflation, ProjectionMapper.ToDomain(settings.GrowthRates));
        saved.ChangeSwings(ProjectionMapper.ToSwings(settings.GrowthRates));
        saved.ChangeSaving(settings.MonthlySaving, settings.AddFreedPayments);
        saved.ChangeAddedRises(settings.AddedRises);
        saved.ChangeGoal(ProjectionMapper.ToDomain(settings.Goal));
        saved.ChangeWithdrawals(settings.Withdrawals.Select(ProjectionMapper.ToDomain).ToList());

        await context.SaveChangesAsync(cancellationToken);

        Logger.LogChanged(UserId, "changed", "net worth projection settings", saved.Id);

        return await ProjectAsync(context, saved, ProjectionWhatIf.None, cancellationToken);
    }

    /// <summary>
    /// The projection from the latest net worth to the target age, the what if tried on it. Nothing's projected
    /// until the user says when they were born, nor once they're at the target age.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="settings">What it assumes.</param>
    /// <param name="whatIf">The change to try.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<NetWorthProjection> ProjectAsync(FinanceTrackerContext context,
        DomainProjectionSettings settings, ProjectionWhatIf whatIf, CancellationToken cancellationToken)
    {
        DateOnly today = _timeProvider.Today;
        DateOnly thisMonth = new(today.Year, today.Month, 1);
        AccountsInView view = await _accountScope.ResolveAsync(context, cancellationToken);

        WorkedOutSaving workedOut = await ProjectionSaving.WorkOutAsync(context, view, thisMonth,
            _timeProvider.LocalTimeZone, cancellationToken);

        decimal saving = (settings.MonthlySaving ?? workedOut.Monthly ?? 0) + whatIf.ExtraMonthlySaving;

        int targetAge = Math.Clamp(settings.TargetAge + whatIf.YearsLater, DomainProjectionSettings.YoungestTargetAge,
            DomainProjectionSettings.OldestTargetAge);

        ProjectionSettings shown = ProjectionMapper.ToContract(settings);

        if (settings.BornIn is not { } bornIn)
        {
            return Unprojected(shown, targetAge, saving, workedOut, needsBornIn: true);
        }

        int months = MonthsBetween(thisMonth, bornIn.AddYears(targetAge));

        if (months <= 0)
        {
            return Unprojected(shown, targetAge, saving, workedOut, needsBornIn: false);
        }

        List<NetWorthLine> lines = await LatestLinesAsync(context, view, cancellationToken);
        List<Debt> linkedDebts = await LinkedDebtsAsync(context, view, cancellationToken);
        ProjectionInputs inputs = ProjectionStart.Build(lines, linkedDebts, saving);

        ProjectionAssumptions assumptions = new(settings.Inflation, settings.GrowthRates, settings.AddFreedPayments)
        {
            Swings = settings.Swings,
            AddedRises = settings.AddedStaysLevel != true,
            Withdrawals = settings.Withdrawals,
            Goal = settings.Goal
        };

        ProjectionOutcome outcome = NetWorthProjector.Project(inputs, assumptions, thisMonth, bornIn, months);

        return new NetWorthProjection
        {
            Settings = shown,
            TargetAge = targetAge,
            MonthlySaving = saving,
            MonthlyIntoAssets = inputs.Assets.Sum(static x => x.AddedEachMonth),
            WorkedOutSaving = workedOut.Monthly,
            WorkedOutMonths = workedOut.Months,
            RangeInTen = NetWorthProjector.RangeInTen,
            GoalInTen = outcome.GoalInTen,
            Points = outcome.Years.Select(ProjectionMapper.ToContract).ToList(),
            Breakdown = ProjectionMapper.ToContract(outcome.Breakdown),
            Payoffs = outcome.Payoffs.Select(ProjectionMapper.ToContract).ToList(),
            HasHome = inputs.Assets.Any(static x => x.IsHome)
        };
    }

    /// <summary>
    /// A projection with nothing projected, as the user hasn't said when they were born or is past the target age.
    /// </summary>
    /// <param name="settings">What it assumes.</param>
    /// <param name="targetAge">The age it runs to.</param>
    /// <param name="saving">What it saves a month.</param>
    /// <param name="workedOut">What the user saved a month from their transactions.</param>
    /// <param name="needsBornIn">Whether it's for want of when they were born.</param>
    private static NetWorthProjection Unprojected(ProjectionSettings settings, int targetAge, decimal saving,
        WorkedOutSaving workedOut, bool needsBornIn) => new()
    {
        Settings = settings,
        NeedsBornIn = needsBornIn,
        IsPastTargetAge = !needsBornIn,
        TargetAge = targetAge,
        MonthlySaving = saving,
        WorkedOutSaving = workedOut.Monthly,
        WorkedOutMonths = workedOut.Months,
        RangeInTen = NetWorthProjector.RangeInTen
    };

    /// <summary>
    /// The whole months from <paramref name="from"/> to <paramref name="to"/>, negative when it's before.
    /// </summary>
    /// <param name="from">The first day of the month it starts.</param>
    /// <param name="to">A day in the month it ends.</param>
    private static int MonthsBetween(DateOnly from, DateOnly to) =>
        (to.Year - from.Year) * 12 + to.Month - from.Month;

    /// <summary>
    /// The latest net worth's lines with what each came from, as of the latest day it was worked out, today when it
    /// never has been.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="view">The accounts the user sees.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<NetWorthLine>> LatestLinesAsync(FinanceTrackerContext context, AccountsInView view,
        CancellationToken cancellationToken)
    {
        DateOnly day = await context.NetWorthSnapshots.OwnedBy(UserId)
            .Select(static x => (DateOnly?)x.Date)
            .MaxAsync(cancellationToken) ?? _timeProvider.Today;

        SharedDebtsOwed sharedDebts = await SharedDebtsOwed.LoadAsync(context, UserId, view,
            _timeProvider.LocalTimeZone, cancellationToken);
        OwnDebtsLeftOut leftOut = await OwnDebtsLeftOut.LoadAsync(context, UserId, view,
            _timeProvider.LocalTimeZone, cancellationToken);
        List<ValuedAsset> assets = await SharedAssets.ValuedForAsync(context, UserId, view.IsJustMe,
            _timeProvider.LocalTimeZone, cancellationToken);

        return await LinesAsync(context, view, sharedDebts, leftOut, assets, day, cancellationToken);
    }

    /// <summary>
    /// The user's own debts linked to an account, those Just me leaves out left out.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="view">The accounts the user sees.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<Debt>> LinkedDebtsAsync(FinanceTrackerContext context, AccountsInView view,
        CancellationToken cancellationToken)
    {
        OwnDebtsLeftOut leftOut = await OwnDebtsLeftOut.LoadAsync(context, UserId, view,
            _timeProvider.LocalTimeZone, cancellationToken);
        return (await context.Debts.OwnedBy(UserId).AsNoTracking()
                .Where(static x => x.AccountId != null)
                .ToListAsync(cancellationToken))
            .Where(x => !leftOut.Ids.Contains(x.Id))
            .ToList();
    }

    /// <summary>
    /// The user's own daily net worth with the balances of the accounts shared with them added in, each shared account
    /// counted from its owner's daily snapshots. A day either side lacks carries the last known one forward, so the
    /// line doesn't dip where one history starts later than the other. Their own copy of a joint account is taken
    /// back out of their totals, the shown copy counts it once, and on the days its connection had lapsed with the
    /// hidden copy's balance, see <see cref="JointGapBalances"/>. Debts shared with them not linked to an account count
    /// as owed, see <see cref="SharedDebtsOwed"/>.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="view">The accounts the user sees.</param>
    /// <param name="own">The user's own daily net worth.</param>
    /// <param name="sharedDebts">The debts shared with the user.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<List<NetWorthPoint>> WithSharedAccountsAsync(FinanceTrackerContext context,
        AccountsInView view, List<NetWorthSnapshot> own, SharedDebtsOwed sharedDebts,
        CancellationToken cancellationToken)
    {
        List<NetWorthPoint> ownPoints = own.Select(ToPoint).ToList();
        if (view.SharedAccountIds.Count == 0 && view.HiddenAccountIds.Count == 0 &&
            view.FillingAccounts.Count == 0 && sharedDebts.IsEmpty)
        {
            return ownPoints;
        }

        JointGapBalances gaps = await JointGapBalances.LoadAsync(context, view, cancellationToken);

        // Money isn't converted, so an account in another currency isn't in their own totals, nor added here
        List<Guid> sharedIds = view.SharedAccountIds.ToList();
        List<Guid> hiddenIds = view.HiddenAccountIds.ToList();
        HashSet<Guid> otherCurrencies =
            await OtherCurrencyAccounts.LoadAsync(context, sharedIds.Concat(hiddenIds), cancellationToken);

        List<BalanceSnapshot> shared = (await context.BalanceSnapshots.AsNoTracking()
                .Where(x => sharedIds.Contains(x.AccountId))
                .ToListAsync(cancellationToken))
            .Where(x => !otherCurrencies.Contains(x.AccountId))
            .ToList();

        // In their own totals on the days they were snapshotted, so taken out on those days
        ILookup<DateOnly, BalanceSnapshot> hidden = (await context.BalanceSnapshots.AsNoTracking()
                .Where(x => hiddenIds.Contains(x.AccountId))
                .ToListAsync(cancellationToken))
            .Where(x => !otherCurrencies.Contains(x.AccountId))
            .ToLookup(static x => x.Date);

        if (shared.Count == 0 && hidden.Count == 0 && gaps.IsEmpty && sharedDebts.IsEmpty)
        {
            return ownPoints;
        }

        List<DateOnly> days = ownPoints.Select(static x => x.Date)
            .Union(shared.Select(static x => x.Date))
            .Union(gaps.Days)
            .Order()
            .ToList();
        Dictionary<DateOnly, NetWorthPoint> ownByDay = ownPoints.ToDictionary(static x => x.Date);
        List<IGrouping<Guid, BalanceSnapshot>> byAccount = shared.GroupBy(static x => x.AccountId).ToList();

        List<NetWorthPoint> combined = [];
        NetWorthPoint? lastOwn = null;
        foreach (DateOnly day in days)
        {
            if (ownByDay.TryGetValue(day, out NetWorthPoint? ownToday))
            {
                lastOwn = ownToday;
            }

            NetWorthTally tally = new(lastOwn);
            if (lastOwn is not null)
            {
                foreach (BalanceSnapshot copy in hidden[lastOwn.Date])
                {
                    tally.Remove(copy);
                }
            }

            foreach (IGrouping<Guid, BalanceSnapshot> account in byAccount)
            {
                BalanceSnapshot? latest = account.Where(x => x.Date <= day).MaxBy(static x => x.Date);
                if (latest is not null)
                {
                    tally.Add(latest);
                }
            }

            gaps.Adjust(tally, day, lastOwn);
            tally.AddOwed(sharedDebts.Owed.On(day));
            combined.Add(tally.ToPoint(day));
        }

        return combined;
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<AccountBalanceHistory> GetBalanceHistoriesAsync(DateOnly? from,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        AccountsInView view = await _accountScope.ResolveAsync(context, cancellationToken);
        IQueryable<BalanceSnapshot> snapshots = context.BalanceSnapshots.InView(view).AsNoTracking();
        if (from is { } first)
        {
            snapshots = snapshots.Where(x => x.Date >= first);
        }

        List<BalanceSnapshot> loaded = await snapshots.OrderBy(static x => x.Date).ToListAsync(cancellationToken);
        JointGapBalances gaps = await JointGapBalances.LoadAsync(context, view, cancellationToken);

        foreach (IGrouping<Guid, BalanceSnapshot> account in loaded.GroupBy(static x => x.AccountId))
        {
            List<BalancePoint> points = gaps.History(account.Key, account.Select(ToPoint).ToList());
            yield return new AccountBalanceHistory
            {
                AccountId = account.Key,
                Points = points.Where(x => from is null || x.Date >= from).ToList()
            };
        }
    }

    /// <summary>
    /// A day's balance as the API sends it.
    /// </summary>
    /// <param name="snapshot">The balance.</param>
    internal static BalancePoint ToPoint(BalanceSnapshot snapshot) => new()
    {
        Date = snapshot.Date,
        Amount = snapshot.Balance.Current,
        IsDerived = snapshot.Source == BalanceSnapshotSource.Derived
    };

    /// <summary>
    /// A day's net worth as the API sends it.
    /// </summary>
    /// <param name="snapshot">The net worth.</param>
    private static NetWorthPoint ToPoint(NetWorthSnapshot snapshot) => new()
    {
        Date = snapshot.Date,
        Assets = snapshot.Assets,
        Liabilities = snapshot.Liabilities,
        NetWorth = snapshot.NetWorth,
        IsDerived = snapshot.IsDerived,
        IsStale = snapshot.IsStale
    };

    /// <summary>
    /// <paramref name="latest"/> less the last net worth before <paramref name="start"/>, null when there's none.
    /// </summary>
    /// <param name="history">The net worth history.</param>
    /// <param name="latest">The latest net worth.</param>
    /// <param name="start">The start of the range.</param>
    private static decimal? ChangeSince(List<NetWorthPoint> history, NetWorthPoint latest, DateOnly start)
    {
        NetWorthPoint? before = history.LastOrDefault(x => x.Date < start);

        if (before is null)
        {
            return null;
        }

        return latest.NetWorth - before.NetWorth;
    }

    /// <summary>
    /// Each account and card's balance on <paramref name="day"/>, what each debt not linked to an account owed, and
    /// what each asset was worth, each with what it came from. An account in another currency than the app's says
    /// which, as it isn't counted.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="view">The accounts the user sees.</param>
    /// <param name="sharedDebts">The debts shared with the user.</param>
    /// <param name="leftOut">The user's own debts Just me leaves out.</param>
    /// <param name="assets">The assets the user sees.</param>
    /// <param name="day">The day.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<NetWorthLine>> LinesAsync(FinanceTrackerContext context, AccountsInView view,
        SharedDebtsOwed sharedDebts, OwnDebtsLeftOut leftOut, List<ValuedAsset> assets, DateOnly day,
        CancellationToken cancellationToken)
    {
        Dictionary<Guid, BankAccount> accounts = await context.BankAccounts.InView(view).AsNoTracking()
            .ToDictionaryAsync(static x => x.Id, cancellationToken);

        List<BalanceSnapshot> balances = await context.BalanceSnapshots.OwnedBy(UserId).AsNoTracking()
            .Where(x => x.Date == day)
            .ToListAsync(cancellationToken);

        // A shared account counts as of its latest balance by then, as the line above does
        List<Guid> sharedIds = view.SharedAccountIds.ToList();

        List<BalanceSnapshot> shared = await context.BalanceSnapshots.AsNoTracking()
            .Where(x => sharedIds.Contains(x.AccountId) && x.Date <= day)
            .ToListAsync(cancellationToken);

        balances.AddRange(shared.GroupBy(static x => x.AccountId).Select(static x => x.MaxBy(s => s.Date)!));
        JointGapBalances gaps = await JointGapBalances.LoadAsync(context, view, cancellationToken);

        List<NetWorthLine> lines = [];

        foreach (BalanceSnapshot balance in balances)
        {
            if (!accounts.TryGetValue(balance.AccountId, out BankAccount? account))
            {
                continue;
            }

            NetWorthItemKind kind = NetWorthItemKind.Account;

            if (account.Kind == BankAccountKind.Card)
            {
                kind = NetWorthItemKind.Card;
            }

            string? currency = null;

            if (!AppCurrency.IsApps(account.Currency, CultureInfo.CurrentCulture))
            {
                currency = account.Currency.ToUpperInvariant();
            }

            NetWorthItem item = new()
            {
                Name = account.DisplayName,
                Kind = kind,
                Amount = gaps.BalanceOn(account.Id, day, balance.Balance.Current),
                Currency = currency
            };

            lines.Add(new NetWorthLine(item, account.Id, null, null));
        }

        lines.AddRange(await DebtsAsync(context, leftOut, day, cancellationToken));

        // Those valued by then, an asset sold and valued at nothing left out. Another person's says whose
        lines.AddRange(assets
            .Select(x => new NetWorthLine(new NetWorthItem
            {
                Name = SharedName(x.Asset.Name, x.Visible.SharedBy),
                Kind = NetWorthItemKind.Asset,
                Amount = x.ValueOn(day) ?? 0
            }, null, null, x))
            .Where(static x => x.Item.Amount > 0));

        // Another person's, shared with them, saying whose
        lines.AddRange(sharedDebts.Debts
            .Select(x => new NetWorthLine(new NetWorthItem
            {
                Name = $"{x.Item.Name} · {x.SharedBy}'s",
                Kind = NetWorthItemKind.Debt,
                Amount = -sharedDebts.OwedOn(x, day)
            }, null, x.Item, null))
            .Where(static x => x.Item.Amount < 0));

        return lines.OrderByDescending(static x => Math.Abs(x.Item.Amount)).ToList();
    }

    /// <summary>
    /// Its name, saying whose when it's someone else's, e.g. <c>Home · Sam's</c>.
    /// </summary>
    /// <param name="name">Its name.</param>
    /// <param name="sharedBy">Who shares it with the user, null when it's their own.</param>
    private static string SharedName(string name, string? sharedBy)
    {
        if (sharedBy is null)
        {
            return name;
        }

        return $"{name} · {sharedBy}'s";
    }

    /// <summary>
    /// What each debt not linked to an account owed on <paramref name="day"/>, those paid off and those Just me
    /// leaves out left out. A linked one is in its account's balance already.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="leftOut">The user's own debts Just me leaves out.</param>
    /// <param name="day">The day.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<NetWorthLine>> DebtsAsync(FinanceTrackerContext context, OwnDebtsLeftOut leftOut,
        DateOnly day, CancellationToken cancellationToken)
    {
        List<Debt> debts = (await context.Debts.OwnedBy(UserId).AsNoTracking()
                .Where(static x => x.AccountId == null)
                .ToListAsync(cancellationToken))
            .Where(x => !leftOut.Ids.Contains(x.Id))
            .ToList();

        if (debts.Count == 0)
        {
            return [];
        }

        List<BankTransaction> payments = await context.BankTransactions.OwnedBy(UserId).AsNoTracking()
            .Where(static x => x.DebtPayment != null && x.DebtPayment.DebtId != null)
            .ToListAsync(cancellationToken);

        return debts
            .Select(x => new NetWorthLine(new NetWorthItem
            {
                Name = x.Name,
                Kind = NetWorthItemKind.Debt,
                Amount = -DebtCalculator.OwedOn(x, payments, _timeProvider.LocalTimeZone, day)
            }, null, x, null))
            .Where(static x => x.Item.Amount < 0)
            .ToList();
    }
}
