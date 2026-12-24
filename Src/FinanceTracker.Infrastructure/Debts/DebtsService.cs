using System.Runtime.CompilerServices;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Debts;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Assets;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.Debts;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Balances;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Rules;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Assets;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Infrastructure.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Debt = FinanceTracker.Contracts.Debts.Debt;
using DebtForecast = FinanceTracker.Contracts.Debts.DebtForecast;
using DebtPayoffPlan = FinanceTracker.Contracts.Debts.DebtPayoffPlan;
using DebtPayoffSettings = FinanceTracker.Contracts.Debts.DebtPayoffSettings;
using DomainDebt = FinanceTracker.Domain.Debts.Debt;
using DomainDebtPayoffSettings = FinanceTracker.Domain.Debts.DebtPayoffSettings;
using DomainPayoffStrategy = FinanceTracker.Domain.Debts.PayoffStrategy;
using Transaction = FinanceTracker.Contracts.Transactions.Transaction;

namespace FinanceTracker.Infrastructure.Debts;

/// <inheritdoc cref="IDebtsService"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IDebtsService>]
public class DebtsService : ServiceBase<DebtsService>, IDebtsService
{
    private readonly TimeProvider _timeProvider;
    private readonly IAccountScope _accountScope;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="accountScope">Which accounts the user can see and change.</param>
    public DebtsService(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<DebtsService> logger,
        TimeProvider timeProvider, IAccountScope accountScope) : base(currentUser, financeTrackerContextFactory, logger)
    {
        _timeProvider = timeProvider;
        _accountScope = accountScope;
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<Debt> GetDebtsAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // Their own and those shared with them, whichever view they chose, so any can be picked. Names are
        // encrypted, so they're ordered once decrypted
        AccountsInView all = await _accountScope.ResolveAllAsync(context, cancellationToken);
        AccountsInView view = await _accountScope.ResolveAsync(context, cancellationToken);
        List<VisibleItem<DomainDebt>> debts = await SharedDebts.ForAsync(context, UserId, all, cancellationToken);
        Dictionary<Guid, DebtFigures> figures = await SharedDebts.FiguresAsync(context, all, debts, cancellationToken);
        Dictionary<Guid, string> accountNames = await AccountNamesAsync(context, all, cancellationToken);
        Dictionary<Guid, DebtProperty> properties = await PropertiesAsync(context, debts, cancellationToken);

        foreach (VisibleItem<DomainDebt> debt in debts.OrderBy(static x => x.Item.Name,
                     StringComparer.CurrentCultureIgnoreCase))
        {
            yield return ToContract(debt, figures[debt.Item.Id], accountNames, properties,
                HouseholdBelonging.IsInView(debt.Item, view, debt.IsOwn));
        }
    }

    /// <inheritdoc/>
    public async Task<DebtDetail> GetDebtAsync(Guid id, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        AccountsInView all = await _accountScope.ResolveAllAsync(context, cancellationToken);
        VisibleItem<DomainDebt> visible = await VisibleAsync(context, all, id, mustChange: false, cancellationToken);
        DebtFigures figures = (await SharedDebts.FiguresAsync(context, all, [visible], cancellationToken))[id];
        Dictionary<Guid, string> accountNames = await AccountNamesAsync(context, all, cancellationToken);

        // Its figures come from all its payments, but only those on accounts the user sees are listed
        List<BankTransaction> seen = await context.BankTransactions.InView(all).AsNoTracking()
            .Where(x => x.DebtPayment != null && x.DebtPayment.DebtId == id)
            .ToListAsync(cancellationToken);

        Dictionary<Guid, string> ruleNames = await LoadRuleNamesAsync(context, [visible.Item.UserId, UserId], seen,
            cancellationToken);

        // Dates are encrypted, so they're ordered once decrypted
        List<DebtPaymentItem> items = seen
            .OrderByDescending(static x => x.OccurredAt)
            .ThenByDescending(static x => x.Id)
            .Select(x => DebtMapper.ToItem(x, accountNames.GetValueOrDefault(x.AccountId) ?? string.Empty,
                RuleName(ruleNames, x.DebtPayment!.RuleId)))
            .ToList();

        IReadOnlyList<DebtBalance> history = await HistoryAsync(context, visible.Item, figures.Payments,
            cancellationToken);

        Dictionary<Guid, DebtProperty> properties = await PropertiesAsync(context, [visible], cancellationToken);

        return new DebtDetail
        {
            Debt = ToContract(visible, figures, accountNames, properties),
            Payments = items,
            History = history.Select(DebtMapper.ToContract).ToList()
        };
    }

    /// <inheritdoc/>
    public async Task<Debt> AddDebtAsync(SaveDebt debt, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        await EnsureNameIsFreeAsync(context, UserId, debt.Name, null, cancellationToken);

        DomainDebt added = new(UserId, debt.Name, debt.Lender, debt.StartingBalance, debt.StartedOn,
            debt.InterestRate, debt.MonthlyPayment);

        added.SetPayOffGoal(debt.PayOffGoal);
        await LinkAsync(context, added, debt.AccountId, cancellationToken);
        await SetMortgageAsync(context, added, debt, cancellationToken);

        await HouseholdBelonging.BelongToAsync(context, added, UserId, debt.BelongsToHouseholdMemberId,
            cancellationToken);

        context.Debts.Add(added);
        await NameCheck.SaveKeepingNamesApartAsync(context, NameTakenException.Debt, debt.Name, cancellationToken);
        Logger.LogChanged(UserId, "created", "debt", added.Id);

        return await ToContractAsync(context, new VisibleItem<DomainDebt>(added, null, true), cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<Debt> UpdateDebtAsync(Guid id, SaveDebt debt, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // Their own, or one shared with them with changes allowed, which keeps the account its owner chose
        AccountsInView all = await _accountScope.ResolveAllAsync(context, cancellationToken);
        VisibleItem<DomainDebt> visible = await VisibleAsync(context, all, id, mustChange: true, cancellationToken);
        DomainDebt updated = await context.Debts.SingleAsync(x => x.Id == id, cancellationToken);
        context.RecordSharedChange(UserId, updated, SharedThing.Debt, SharedChange.Changed);

        if (!visible.IsOwn && debt.AccountId != updated.AccountId)
        {
            throw new DomainRuleException("Only its owner can change which account a shared debt follows.");
        }

        await EnsureNameIsFreeAsync(context, updated.UserId, debt.Name, id, cancellationToken);
        updated.Rename(debt.Name);
        updated.ChangeLender(debt.Lender);
        updated.ChangeStartingBalance(debt.StartingBalance, debt.StartedOn);
        updated.ChangeInterestRate(debt.InterestRate);
        updated.ChangeMonthlyPayment(debt.MonthlyPayment);
        updated.SetPayOffGoal(debt.PayOffGoal);
        await SetMortgageAsync(context, updated, debt, cancellationToken);

        await HouseholdBelonging.BelongToAsync(context, updated, UserId, debt.BelongsToHouseholdMemberId,
            cancellationToken);

        if (visible.IsOwn)
        {
            await LinkAsync(context, updated, debt.AccountId, cancellationToken);
        }

        await NameCheck.SaveKeepingNamesApartAsync(context, NameTakenException.Debt, debt.Name, cancellationToken);
        Logger.LogChanged(UserId, "updated", "debt", id);

        return await ToContractAsync(context, visible with { Item = updated }, cancellationToken);
    }

    /// <summary>
    /// Paid off debts count, as their payments still name them.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="ownerId">The owner.</param>
    /// <param name="name">The debt's name.</param>
    /// <param name="exceptId">The one being renamed, which can keep its own name, null for a new one.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NameTakenException">Another of <paramref name="ownerId"/>'s debts is called
    /// <paramref name="name"/>.</exception>
    private static async Task EnsureNameIsFreeAsync(FinanceTrackerContext context, Guid ownerId, string name,
        Guid? exceptId, CancellationToken cancellationToken)
    {
        List<DomainDebt> existing = await context.Debts.OwnedBy(ownerId).AsNoTracking().ToListAsync(cancellationToken);
        NameCheck.EnsureFree(existing.Select(static x => (x.Id, x.Name)), name, exceptId, NameTakenException.Debt);
    }

    /// <inheritdoc/>
    public async Task DeleteDebtAsync(Guid id, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        DomainDebt debt = await context.Debts.OwnedBy(UserId)
            .SingleOrNotFoundAsync(x => x.Id == id, "debt", cancellationToken);

        // Whoever's transaction pays it, they may have let the user say theirs does
        List<BankTransaction> payments = await context.BankTransactions
            .Where(x => x.DebtPayment != null && x.DebtPayment.DebtId == id)
            .ToListAsync(cancellationToken);

        foreach (BankTransaction payment in payments)
        {
            payment.RemoveDeletedDebt(id);
        }

        // Action ids are inside each rule's JSON, so every rule is checked
        List<Rule> rules = await context.Rules.OwnedBy(UserId).ToListAsync(cancellationToken);
        int rulesChanged = 0;

        foreach (Rule rule in rules)
        {
            if (rule.RemoveDebt(id))
            {
                rulesChanged++;
            }
        }

        context.Debts.Remove(debt);
        await context.SaveChangesAsync(cancellationToken);

        Logger.LogDeletedDebt(UserId, id, payments.Count, rulesChanged);
    }

    /// <inheritdoc/>
    public async Task<DebtForecast> ForecastAsync(Guid id, decimal monthlyPayment, decimal oneOffPayment,
        CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(monthlyPayment);
        ArgumentOutOfRangeException.ThrowIfNegative(oneOffPayment);

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        AccountsInView all = await _accountScope.ResolveAllAsync(context, cancellationToken);
        VisibleItem<DomainDebt> visible = await VisibleAsync(context, all, id, mustChange: false, cancellationToken);
        DebtFigures figures = (await SharedDebts.FiguresAsync(context, all, [visible], cancellationToken))[id];
        DebtProgress progress = Progress(visible.Item, figures);

        // Paid off today, what's left goes on as before at the new monthly payment
        decimal left = Math.Max(0, progress.Owed - oneOffPayment);

        return DebtMapper.ToContract(DebtCalculator.Forecast(left, visible.Item.InterestRate, monthlyPayment,
            _timeProvider.Today));
    }

    /// <inheritdoc/>
    public Task<DebtPayoffPlan> GetPayoffPlanAsync(DebtPayoffSettings? tryOut,
        CancellationToken cancellationToken) =>
        GetPayoffPlanAsync(tryOut, ignoreView: false, cancellationToken);

    /// <inheritdoc/>
    public async Task<DebtPayoffPlan> GetPayoffPlanAsync(DebtPayoffSettings? tryOut, bool ignoreView,
        CancellationToken cancellationToken)
    {
        if (tryOut is not null)
        {
            return await PlanAsync(tryOut, ignoreView, cancellationToken);
        }

        DebtPayoffSettings saved;

        await using (FinanceTrackerContext context =
                     await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken))
        {
            saved = DebtMapper.ToContract(await PayoffSettingsAsync(context, addNew: false, cancellationToken));
        }

        return await PlanAsync(saved, ignoreView, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<DebtPayoffPlan> SavePayoffSettingsAsync(DebtPayoffSettings settings,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(settings);

        DebtPayoffSettings saved;

        await using (FinanceTrackerContext context =
                     await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken))
        {
            DomainDebtPayoffSettings changed = await PayoffSettingsAsync(context, addNew: true, cancellationToken);
            changed.Change(DebtMapper.ToDomain(settings.Strategy), settings.Extra, settings.IncludeMortgages);
            await context.SaveChangesAsync(cancellationToken);

            Logger.LogChanged(UserId, "changed", "debt payoff settings", changed.Id);
            saved = DebtMapper.ToContract(changed);
        }

        return await PlanAsync(saved, ignoreView: false, cancellationToken);
    }

    /// <summary>
    /// The user's payoff settings, or new ones as they start when they've never changed them. New ones are only saved
    /// when <paramref name="addNew"/>.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="addNew">Whether new ones are added to the context, to be saved.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<DomainDebtPayoffSettings> PayoffSettingsAsync(FinanceTrackerContext context, bool addNew,
        CancellationToken cancellationToken)
    {
        DomainDebtPayoffSettings? settings = await context.DebtPayoffSettings.OwnedBy(UserId)
            .SingleOrDefaultAsync(cancellationToken);

        if (settings is not null)
        {
            return settings;
        }

        settings = new DomainDebtPayoffSettings(UserId);

        if (addNew)
        {
            context.DebtPayoffSettings.Add(settings);
        }

        return settings;
    }

    /// <summary>
    /// The plan each way for the debts in the user's view still owing, or all they see, mortgages only when
    /// <paramref name="settings"/> say.
    /// </summary>
    /// <param name="settings">What the plan's worked out with.</param>
    /// <param name="ignoreView">Whether to plan every debt they see, whichever view they chose.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<DebtPayoffPlan> PlanAsync(DebtPayoffSettings settings, bool ignoreView,
        CancellationToken cancellationToken)
    {
        List<Debt> owing = await GetDebtsAsync(cancellationToken)
            .Where(x => x.Owed > 0 && (ignoreView || x.IsInView))
            .ToListAsync(cancellationToken);

        Dictionary<Guid, Debt> planned = owing
            .Where(x => settings.IncludeMortgages || !x.IsMortgage)
            .ToDictionary(static x => x.Id);

        List<DebtToPlan> debts = planned.Values
            .Select(static x => new DebtToPlan(x.Id, x.Owed, x.InterestRate, x.MonthlyPayment))
            .ToList();

        DateOnly today = _timeProvider.Today;

        Domain.Debts.DebtPayoffPlan avalanche = DebtPayoffPlanner.Plan(debts, settings.Extra,
            DomainPayoffStrategy.Avalanche, today);

        Domain.Debts.DebtPayoffPlan snowball = DebtPayoffPlanner.Plan(debts, settings.Extra,
            DomainPayoffStrategy.Snowball, today);

        return new DebtPayoffPlan
        {
            Settings = settings,
            Avalanche = DebtMapper.ToContract(avalanche, planned),
            Snowball = DebtMapper.ToContract(snowball, planned),
            AsTheyAre = DebtMapper.ToContract(DebtPayoffPlanner.AsTheyAre(debts, today), planned),
            MortgagesLeftOut = owing.Count - planned.Count
        };
    }

    /// <inheritdoc/>
    public async Task<Transaction> PayDebtAsync(Guid transactionId, PayDebt payment,
        CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // Their own, or one on an account shared with them with changes allowed, paying one of their own debts or one
        // shared with them. Their own is shared with the transaction's owner, so they see what it's called
        AccountsInView changeable = await _accountScope.ResolveChangeableAsync(context, cancellationToken);

        BankTransaction transaction = await context.BankTransactions.ChangeableIn(changeable)
            .SingleOrNotFoundAsync(x => x.Id == transactionId, "transaction", cancellationToken);

        // Their own, or one shared with them
        VisibleItem<DomainDebt>? debt = null;

        if (payment.DebtId is { } debtId)
        {
            AccountsInView all = await _accountScope.ResolveAllAsync(context, cancellationToken);
            debt = await VisibleAsync(context, all, debtId, mustChange: false, cancellationToken);
        }

        await DebtPayments.PayAsync(context, UserId, transaction, debt, _timeProvider.UtcNow, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
        Logger.LogChanged(UserId, "set the debt paid by", "transaction", transactionId);

        AccountsInView view = await _accountScope.ResolveAllAsync(context, cancellationToken);

        TransactionMapper mapper = await TransactionMapper.LoadAsync(context, view, [transaction],
            _timeProvider.LocalTimeZone, cancellationToken);

        return mapper.ToContract(transaction);
    }

    /// <summary>
    /// Links <paramref name="debt"/> to <paramref name="accountId"/>, or works it out from its payments again when
    /// null.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="debt">The debt.</param>
    /// <param name="accountId">The account.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="InvalidOperationException">The account doesn't exist or isn't the user's.</exception>
    private async Task LinkAsync(FinanceTrackerContext context, DomainDebt debt, Guid? accountId,
        CancellationToken cancellationToken)
    {
        if (accountId is not { } id)
        {
            debt.UnlinkAccount();

            return;
        }

        BankAccount? account = await context.BankAccounts.OwnedBy(UserId).AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);

        if (account is null)
        {
            throw new DomainRuleException("A debt can only follow the user's own accounts.");
        }

        debt.LinkAccount(account);
    }

    /// <summary>
    /// The linked account's daily balances, the last of each month and the latest, or the debt worked out from its
    /// payments when it isn't linked.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="debt">The debt.</param>
    /// <param name="payments">The debt's payments.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<IReadOnlyList<DebtBalance>> HistoryAsync(FinanceTrackerContext context, DomainDebt debt,
        List<BankTransaction> payments, CancellationToken cancellationToken)
    {
        DateOnly today = _timeProvider.Today;

        if (debt.AccountId is not { } accountId)
        {
            return DebtCalculator.History(debt, payments, _timeProvider.LocalTimeZone, today);
        }

        // The account it follows is always its owner's
        List<BalanceSnapshot> snapshots = await context.BalanceSnapshots.OwnedBy(debt.UserId).AsNoTracking()
            .Where(x => x.AccountId == accountId && x.Date >= debt.StartedOn && x.Date <= today)
            .ToListAsync(cancellationToken);

        List<BalanceSnapshot> ordered = snapshots.OrderBy(static x => x.Date).ToList();
        List<DebtBalance> history = [];

        for (int i = 0; i < ordered.Count; i++)
        {
            BalanceSnapshot snapshot = ordered[i];
            bool isLast = i == ordered.Count - 1;

            bool endsItsMonth = isLast || ordered[i + 1].Date.Month != snapshot.Date.Month ||
                                ordered[i + 1].Date.Year != snapshot.Date.Year;

            if (endsItsMonth)
            {
                history.Add(new DebtBalance(snapshot.Date, Math.Max(0, -snapshot.Balance.Current)));
            }
        }

        return history;
    }

    /// <summary>
    /// How a debt is doing today.
    /// </summary>
    /// <param name="debt">The debt.</param>
    /// <param name="figures">Its account and payments.</param>
    private DebtProgress Progress(DomainDebt debt, DebtFigures figures) =>
        DebtCalculator.Progress(debt, figures.Account, figures.Payments, _timeProvider.LocalTimeZone,
            _timeProvider.Today);

    /// <summary>
    /// A debt as the API sends it, with how it's doing.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="debt">The debt, as the user sees it.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<Debt> ToContractAsync(FinanceTrackerContext context, VisibleItem<DomainDebt> debt,
        CancellationToken cancellationToken)
    {
        AccountsInView all = await _accountScope.ResolveAllAsync(context, cancellationToken);
        DebtFigures figures = (await SharedDebts.FiguresAsync(context, all, [debt], cancellationToken))[debt.Item.Id];
        Dictionary<Guid, string> accountNames = await AccountNamesAsync(context, all, cancellationToken);
        Dictionary<Guid, DebtProperty> properties = await PropertiesAsync(context, [debt], cancellationToken);

        return ToContract(debt, figures, accountNames, properties);
    }

    /// <summary>
    /// A debt as the API sends it, from figures already loaded.
    /// </summary>
    /// <param name="debt">The debt, as the user sees it.</param>
    /// <param name="figures">Its account and payments.</param>
    /// <param name="accountNames">The accounts' names, by id.</param>
    /// <param name="properties">The properties the user sees, by id.</param>
    /// <param name="isInView">Whether it shows in the user's chosen view.</param>
    private Debt ToContract(VisibleItem<DomainDebt> debt, DebtFigures figures, Dictionary<Guid, string> accountNames,
        Dictionary<Guid, DebtProperty> properties, bool isInView = true)
    {
        DebtProperty? property = null;

        if (debt.Item.PropertyId is { } propertyId)
        {
            property = properties.GetValueOrDefault(propertyId);
        }

        return DebtMapper.ToContract(debt.Item, AccountNameOf(debt.Item, accountNames), Progress(debt.Item, figures),
            property, debt.SharedBy, debt.CanChange, isInView);
    }

    /// <summary>
    /// The properties the user sees that <paramref name="debts"/> are on, by id, valued today. Empty when none are.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="debts">The debts.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<Dictionary<Guid, DebtProperty>> PropertiesAsync(FinanceTrackerContext context,
        IReadOnlyCollection<VisibleItem<DomainDebt>> debts, CancellationToken cancellationToken)
    {
        if (!debts.Any(static x => x.Item.PropertyId is not null))
        {
            return [];
        }

        DateOnly today = _timeProvider.Today;

        List<ValuedAsset> assets = await SharedAssets.ValuedForAsync(context, UserId, justMe: false,
            _timeProvider.LocalTimeZone, cancellationToken);

        return assets.ToDictionary(static x => x.Asset.Id,
            x => new DebtProperty(x.Asset.Name, x.ValueOn(today) ?? 0));
    }

    /// <summary>
    /// Makes <paramref name="debt"/> a mortgage or not, as <paramref name="saved"/> says. A property it's newly put on
    /// must be one the user and the debt's owner both see, so the owner sees its loan to value too.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="debt">The debt.</param>
    /// <param name="saved">What the user saved.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NotFoundException">The property isn't one they both see.</exception>
    private async Task SetMortgageAsync(FinanceTrackerContext context, DomainDebt debt, SaveDebt saved,
        CancellationToken cancellationToken)
    {
        if (!saved.IsMortgage)
        {
            debt.MakeNotAMortgage();

            return;
        }

        if (saved.PropertyId is not { } propertyId)
        {
            debt.MakeMortgage(saved.DealEndsOn, null);

            return;
        }

        // Kept as it was, even when the user can't see it, as with the account a shared debt follows
        if (propertyId != debt.PropertyId)
        {
            await SharedAssets.EnsureBothSeeAsync(context, UserId, debt.UserId, propertyId, cancellationToken);
        }

        Asset property = await context.Assets.AsNoTracking().SingleAsync(x => x.Id == propertyId, cancellationToken);
        debt.MakeMortgage(saved.DealEndsOn, property);
    }

    /// <summary>
    /// The name of the account <paramref name="debt"/> follows, private when the user can't see it, null when it
    /// follows none.
    /// </summary>
    /// <param name="debt">The debt.</param>
    /// <param name="accountNames">The accounts' names, by id.</param>
    private static string? AccountNameOf(DomainDebt debt, Dictionary<Guid, string> accountNames)
    {
        if (debt.AccountId is not { } accountId)
        {
            return null;
        }

        return accountNames.GetValueOrDefault(accountId, Rules.SharedRules.PrivateAccountName);
    }

    /// <summary>
    /// The names of the accounts the user sees.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="all">Every account the user sees.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<Dictionary<Guid, string>> AccountNamesAsync(FinanceTrackerContext context,
        AccountsInView all, CancellationToken cancellationToken) =>
        await context.BankAccounts.InView(all).AsNoTracking()
            .ToDictionaryAsync(static x => x.Id, static x => x.DisplayName, cancellationToken);

    /// <summary>
    /// Debt <paramref name="id"/>, the user's own or one shared with them.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="all">Every account the user sees.</param>
    /// <param name="id">Its id.</param>
    /// <param name="mustChange">Whether they must be allowed to change it.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="InvalidOperationException">They can't see it, or can't change it.</exception>
    private async Task<VisibleItem<DomainDebt>> VisibleAsync(FinanceTrackerContext context, AccountsInView all, Guid id,
        bool mustChange, CancellationToken cancellationToken)
    {
        VisibleItem<DomainDebt>? debt = (await SharedDebts.ForAsync(context, UserId, all, cancellationToken))
            .SingleOrDefault(x => x.Item.Id == id);

        if (debt is null || (mustChange && !debt.CanChange))
        {
            throw new NotFoundException($"No debt {id} the user can see or change was found.");
        }

        return debt;
    }

    /// <summary>
    /// The names of the rules that linked <paramref name="payments"/>, <paramref name="people"/>'s, as a debt's
    /// owner's rules and those of anyone they let change its accounts may have. Empty when none did.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="people">The users whose rules may have linked them.</param>
    /// <param name="payments">The debt's payments.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<Dictionary<Guid, string>> LoadRuleNamesAsync(FinanceTrackerContext context,
        IReadOnlyCollection<Guid> people, List<BankTransaction> payments, CancellationToken cancellationToken)
    {
        if (!payments.Exists(static x => x.DebtPayment?.RuleId is not null))
        {
            return [];
        }

        // Names are encrypted, so they're read whole and decrypted
        List<Rule> rules = await context.Rules.OwnedByAny(people).AsNoTracking().ToListAsync(cancellationToken);

        return rules.ToDictionary(static x => x.Id, static x => x.Name);
    }

    /// <summary>
    /// The name of the rule that linked a payment, null when none did.
    /// </summary>
    /// <param name="ruleNames">The rules' names, by id.</param>
    /// <param name="ruleId">The rule, null for none.</param>
    private static string? RuleName(Dictionary<Guid, string> ruleNames, Guid? ruleId)
    {
        if (ruleId is not { } id)
        {
            return null;
        }

        return ruleNames.GetValueOrDefault(id);
    }
}
