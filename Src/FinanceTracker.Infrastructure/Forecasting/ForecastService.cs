using System.Globalization;
using FinanceTracker.Contracts.Account;
using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.Forecasting;
using FinanceTracker.Contracts.Money;
using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Contracts.SavingsGoals;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.Debts;
using FinanceTracker.Domain.Forecasting;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.PayPeriods;
using FinanceTracker.Domain.SavingsGoals;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Bills;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Common.Persistence;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ContractDebt = FinanceTracker.Contracts.Debts.Debt;
using ContractForecast = FinanceTracker.Contracts.Forecasting.CashFlowForecast;
using DomainForecast = FinanceTracker.Domain.Forecasting.CashFlowForecast;
using ForecastAccount = FinanceTracker.Domain.Forecasting.ForecastAccount;
using ForecastDay = FinanceTracker.Domain.Forecasting.ForecastDay;
using ForecastItemKind = FinanceTracker.Domain.Forecasting.ForecastItemKind;
using PayPeriod = FinanceTracker.Domain.PayPeriods.PayPeriod;
using SavingsGoal = FinanceTracker.Contracts.SavingsGoals.SavingsGoal;
using ScenarioChange = FinanceTracker.Domain.Forecasting.ScenarioChange;
using ScenarioChangeKind = FinanceTracker.Domain.Forecasting.ScenarioChangeKind;

namespace FinanceTracker.Infrastructure.Forecasting;

/// <inheritdoc cref="IForecastService"/>
/// <remarks>
/// Gathers what <see cref="CashFlowForecaster"/> works from. That's the accounts in the user's view with their
/// balances less pending, their pay, their bills and any standing orders or direct debits that aren't bills yet,
/// what's left of their budgets each month and of their one-off budgets over their own days, and their payday
/// allocation's lines moving money out. Savings goals and debts are only counted through the payday allocation, as
/// their payments are most often bills already. A what if forecasts again from a copy with its changes made, see
/// <see cref="ForecastWhatIf"/>.
/// </remarks>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IForecastService>]
public class ForecastService : ServiceBase<ForecastService>, IForecastService
{
    /// <summary>
    /// How many months ahead the forecast goes.
    /// </summary>
    public const int MonthsAhead = 3;

    private readonly TimeProvider _timeProvider;
    private readonly IAccountScope _accountScope;
    private readonly IAccountService _accountService;
    private readonly IBudgetsService _budgetsService;
    private readonly IPaydayAllocationService _paydayAllocationService;
    private readonly ISavingsGoalsService _savingsGoalsService;
    private readonly IDebtsService _debtsService;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="accountScope">Which accounts the user sees.</param>
    /// <param name="accountService">Gives the accounts' balances less pending.</param>
    /// <param name="budgetsService">Gives the budgets and their months.</param>
    /// <param name="paydayAllocationService">Gives the payday allocation.</param>
    /// <param name="savingsGoalsService">Gives the savings goals, for what ifs.</param>
    /// <param name="debtsService">Gives the debts, for what ifs.</param>
    public ForecastService(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<ForecastService> logger,
        TimeProvider timeProvider, IAccountScope accountScope, IAccountService accountService,
        IBudgetsService budgetsService, IPaydayAllocationService paydayAllocationService,
        ISavingsGoalsService savingsGoalsService, IDebtsService debtsService)
        : base(currentUser, financeTrackerContextFactory, logger)
    {
        _savingsGoalsService = savingsGoalsService;
        _debtsService = debtsService;
        _timeProvider = timeProvider;
        _accountScope = accountScope;
        _accountService = accountService;
        _budgetsService = budgetsService;
        _paydayAllocationService = paydayAllocationService;
    }

    /// <inheritdoc/>
    public async Task<ContractForecast> GetForecastAsync(CancellationToken cancellationToken)
    {
        ForecastGathered gathered = await GatherAsync(cancellationToken);
        DomainForecast forecast = CashFlowForecaster.Forecast(gathered.Inputs);

        return ForecastMapper.ToContract(forecast, gathered.Inputs.Accounts, gathered.Inputs.Buffer);
    }

    /// <inheritdoc/>
    public async Task<WhatIfResult> WhatIfAsync(TryWhatIf whatIf, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(whatIf);

        ForecastGathered gathered = await GatherAsync(cancellationToken);
        ForecastInputs inputs = gathered.Inputs;

        List<SavingsGoal> goals = await _savingsGoalsService.GetSavingsGoalsAsync(cancellationToken)
            .ToListAsync(cancellationToken);
        List<ContractDebt> debts = await _debtsService.GetDebtsAsync(cancellationToken)
            .ToListAsync(cancellationToken);

        HashSet<Guid> followed = [.. inputs.Accounts.Select(static x => x.Id)];
        WhatIfContext context = new(MonthlyDays(gathered.Paydays, inputs.Today, inputs.Until),
            gathered.SpendingAccountId,
            goals.ToDictionary(static x => x.Id, x => new WhatIfTarget(x.Name, Followed(x.AccountId, followed))),
            debts.ToDictionary(static x => x.Id, x => new WhatIfTarget(x.Name, Followed(x.AccountId, followed))));

        List<ScenarioChange> changes = [.. whatIf.Changes.Select(ForecastScenarioMapper.ToDomain)];
        ForecastInputs changed = ForecastWhatIf.Apply(inputs, changes, context);

        DomainForecast before = CashFlowForecaster.Forecast(inputs);
        DomainForecast after = CashFlowForecaster.Forecast(changed);

        return new WhatIfResult
        {
            Before = Summary(inputs, before),
            After = Summary(changed, after),
            Forecast = ForecastMapper.ToContract(after, inputs.Accounts, inputs.Buffer),
            Goals = [.. WhatIfGoals(goals, changes, inputs.Today)],
            Debts = [.. WhatIfDebts(debts, changes, inputs.Today), .. NewLoans(changes)],
            Gone = [.. changes.Select(x => ForecastWhatIf.IsGone(x, gathered.BillIds, context))]
        };
    }

    /// <summary>
    /// Everything the forecast works from, today's balances, pay, bills, standing orders and direct debits not yet
    /// bills, the payday allocation, budgets and what to keep at least.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<ForecastGathered> GatherAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        DateOnly today = _timeProvider.Today;
        DateOnly until = today.AddMonths(MonthsAhead);
        AccountsInView view = await _accountScope.ResolveAsync(context, cancellationToken);

        // Money isn't converted, so an account in another currency isn't followed, nor what's paid from it
        List<AccountAndTransactions> accounts = await _accountService
            .GetAccountsAndMostRecentTransactionsAsync(0, cancellationToken)
            .Where(static x => AppCurrency.IsApps(x.Currency, CultureInfo.CurrentCulture))
            .ToListAsync(cancellationToken);

        List<ForecastAccount> followed = [.. accounts.Select(static x =>
            new ForecastAccount(x.AccountId, x.AccountName, x.BalanceAfterPending, x.IsSavings))];

        PaySchedule? schedule = await context.PaySchedules.OwnedBy(UserId).AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);

        PayCalendar calendar = schedule?.Calendar(today) ?? PayCalendar.CalendarMonths;
        IReadOnlyList<DateOnly> paydays = ForecastPaydays.After(calendar, today, until);
        Guid? payAccountId = PayAccount(schedule, view, paydays);

        HashSet<Guid> billIds = [];
        List<ForecastItem> items = [];
        items.AddRange(PayItems(schedule, view, paydays));
        items.AddRange(await BillItemsAsync(context, view, today, until, billIds, cancellationToken));
        items.AddRange(await BankListedItemsAsync(context, view, today, until, billIds, cancellationToken));
        items.AddRange(ForecastPaydaySplit.Items(
            await _paydayAllocationService.GetAllocationAsync(cancellationToken), paydays, today));

        Guid? spendingAccountId = payAccountId ?? SpendingAccount(accounts);

        List<ForecastSpread> spreads =
            await BudgetSpreadsAsync(calendar.Containing(today), view, spendingAccountId, today, until,
                cancellationToken);
        spreads.AddRange(await OneOffSpreadsAsync(view, spendingAccountId, until, cancellationToken));

        decimal keepAtLeast = await context.ForecastSettings.OwnedBy(UserId).AsNoTracking()
            .Select(static x => x.KeepAtLeast)
            .SingleOrDefaultAsync(cancellationToken);

        DateOnly? nextPayday = paydays.Count > 0 ? paydays[0] : null;

        ForecastInputs inputs = new(today, until, nextPayday, followed, items, spreads, keepAtLeast);
        return new ForecastGathered(inputs, paydays, spendingAccountId, billIds);
    }

    /// <summary>
    /// The days money put towards a goal or debt each month goes in a what if, each payday, or the first of each month
    /// after today without pay.
    /// </summary>
    /// <param name="paydays">The paydays ahead.</param>
    /// <param name="today">Today where the user is.</param>
    /// <param name="until">The last day forecast.</param>
    private static IReadOnlyList<DateOnly> MonthlyDays(IReadOnlyList<DateOnly> paydays, DateOnly today,
        DateOnly until)
    {
        if (paydays.Count > 0)
        {
            return paydays;
        }

        List<DateOnly> firsts = [];
        for (DateOnly first = new DateOnly(today.Year, today.Month, 1).AddMonths(1); first <= until;
             first = first.AddMonths(1))
        {
            firsts.Add(first);
        }

        return firsts;
    }

    /// <summary>
    /// <paramref name="accountId"/> when the forecast follows it, otherwise null.
    /// </summary>
    /// <param name="accountId">The account, null for none.</param>
    /// <param name="followed">The accounts the forecast follows.</param>
    private static Guid? Followed(Guid? accountId, HashSet<Guid> followed)
    {
        if (accountId is { } id && followed.Contains(id))
        {
            return id;
        }

        return null;
    }

    /// <summary>
    /// The figures a what if compares for one forecast.
    /// </summary>
    /// <param name="inputs">What it worked from.</param>
    /// <param name="forecast">The forecast.</param>
    private static WhatIfSummary Summary(ForecastInputs inputs, DomainForecast forecast)
    {
        ForecastDay lowestAhead = forecast.Days[0];
        foreach (ForecastDay day in forecast.Days)
        {
            if (day.SpendableBalance < lowestAhead.SpendableBalance)
            {
                lowestAhead = day;
            }
        }

        return new WhatIfSummary
        {
            SurplusPerMonth = ForecastSurplus.PerMonth(inputs, forecast),
            SafeToSpendPerDay = forecast.SafeToSpendPerDay,
            LowestBeforePayday = forecast.LowestSpendableBalance,
            LowestBeforePaydayOn = forecast.LowestSpendableOn,
            LowestAhead = lowestAhead.SpendableBalance,
            LowestAheadOn = lowestAhead.On
        };
    }

    /// <summary>
    /// Each goal with a target, when it's reached saving its monthly contribution and with what the changes add.
    /// </summary>
    /// <param name="goals">The user's savings goals.</param>
    /// <param name="changes">The changes tried.</param>
    /// <param name="today">Today where the user is.</param>
    private static IEnumerable<WhatIfGoal> WhatIfGoals(List<SavingsGoal> goals, List<ScenarioChange> changes,
        DateOnly today)
    {
        foreach (SavingsGoal goal in goals.Where(static x => x.Target > 0 && !x.CoversNothing))
        {
            decimal more = MoreEachMonth(changes, ScenarioChangeKind.MoreToGoal, goal.Id);
            yield return new WhatIfGoal
            {
                GoalId = goal.Id,
                Name = goal.Name,
                Reached = goal.Saved >= goal.Target,
                ReachedBy = SavingsGoalCalculator.ReachedBy(goal.Target, goal.Saved, goal.MonthlyContribution, today),
                ReachedByAfter = SavingsGoalCalculator.ReachedBy(goal.Target, goal.Saved,
                    goal.MonthlyContribution + more, today)
            };
        }
    }

    /// <summary>
    /// Each debt still owed, when it's paid off paying its monthly payment and with what the changes add.
    /// </summary>
    /// <param name="debts">The user's debts.</param>
    /// <param name="changes">The changes tried.</param>
    /// <param name="today">Today where the user is.</param>
    private static IEnumerable<WhatIfDebt> WhatIfDebts(List<ContractDebt> debts, List<ScenarioChange> changes,
        DateOnly today)
    {
        foreach (ContractDebt debt in debts.Where(static x => x.Owed > 0))
        {
            decimal more = MoreEachMonth(changes, ScenarioChangeKind.MoreToDebt, debt.Id);
            DebtForecast after = DebtCalculator.Forecast(debt.Owed, debt.InterestRate, debt.MonthlyPayment + more,
                today);

            yield return new WhatIfDebt
            {
                DebtId = debt.Id,
                Name = debt.Name,
                PaidOffOn = debt.Forecast.PaidOffOn,
                Interest = debt.Forecast.Interest,
                PaidOffOnAfter = after.PaidOffOn,
                InterestAfter = after.Interest
            };
        }
    }

    /// <summary>
    /// Each loan the changes take out, paid off with its last repayment, its interest what the repayments come to over
    /// what's borrowed.
    /// </summary>
    /// <param name="changes">The changes tried.</param>
    private static IEnumerable<WhatIfDebt> NewLoans(List<ScenarioChange> changes)
    {
        foreach (ScenarioChange loan in changes.Where(static x => x.Kind == ScenarioChangeKind.TakeLoan))
        {
            if (loan.On is not { } arrives || loan.Repayment is not { } repayment || loan.Months is not { } months)
            {
                continue;
            }

            yield return new WhatIfDebt
            {
                Name = loan.Name ?? "Loan",
                IsNew = true,
                PaidOffOnAfter = arrives.AddMonths(months),
                InterestAfter = Math.Max(0, repayment * months - loan.Amount)
            };
        }
    }

    /// <summary>
    /// What the changes put towards one goal or debt each month, together.
    /// </summary>
    /// <param name="changes">The changes tried.</param>
    /// <param name="kind">Whether it's a goal or a debt.</param>
    /// <param name="targetId">The goal or debt.</param>
    private static decimal MoreEachMonth(List<ScenarioChange> changes, ScenarioChangeKind kind, Guid targetId) =>
        changes.Where(x => x.Kind == kind && x.TargetId == targetId && x.Amount > 0).Sum(static x => x.Amount);

    /// <inheritdoc/>
    public async Task<ContractForecast> ChangeKeepAtLeastAsync(ChangeKeepAtLeast change,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(change);

        await using (FinanceTrackerContext context =
                     await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken))
        {
            ForecastSettings settings = await ForecastSettingsFor.UserAsync(context, UserId, cancellationToken);
            settings.ChangeKeepAtLeast(change.Amount);
            await context.SaveChangesAsync(cancellationToken);
        }

        Logger.LogChangedTheir(UserId, "changed what to keep at least in", "forecast");

        return await GetForecastAsync(cancellationToken);
    }

    /// <summary>
    /// The account the user's pay arrives in, as they see it, null when there's no pay to go by or it's an account
    /// they don't see.
    /// </summary>
    /// <param name="schedule">The user's pay, null when none has been found.</param>
    /// <param name="view">The accounts the user sees.</param>
    /// <param name="paydays">The paydays ahead.</param>
    private static Guid? PayAccount(PaySchedule? schedule, AccountsInView view, IReadOnlyList<DateOnly> paydays)
    {
        if (schedule is null || paydays.Count == 0 || !view.Contains(schedule.AccountId))
        {
            return null;
        }

        return view.ShownAs(schedule.AccountId);
    }

    /// <summary>
    /// The user's pay arriving on each payday ahead, its latest amount.
    /// </summary>
    /// <param name="schedule">The user's pay, null when none has been found.</param>
    /// <param name="view">The accounts the user sees.</param>
    /// <param name="paydays">The paydays ahead.</param>
    private static IEnumerable<ForecastItem> PayItems(PaySchedule? schedule, AccountsInView view,
        IReadOnlyList<DateOnly> paydays)
    {
        if (PayAccount(schedule, view, paydays) is not { } accountId)
        {
            return [];
        }

        return paydays.Select(payday => new ForecastItem(payday, accountId, schedule!.Amount, schedule.Name,
            ForecastItemKind.Pay));
    }

    /// <summary>
    /// Each bill the user sees still to be paid from today to <paramref name="until"/>. A bill whose latest payment
    /// was a move to one of their accounts, such as paying off a card, is forecast as a move there.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="view">The accounts the user sees.</param>
    /// <param name="today">Today where the user is.</param>
    /// <param name="until">The last day forecast.</param>
    /// <param name="billIds">Gains each bill's id.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<ForecastItem>> BillItemsAsync(FinanceTrackerContext context, AccountsInView view,
        DateOnly today, DateOnly until, HashSet<Guid> billIds, CancellationToken cancellationToken)
    {
        List<VisibleItem<Bill>> bills = await SharedBills.ForAsync(context, UserId, view, cancellationToken);

        ILookup<Guid, BankTransaction> payments = (await SharedBills.PaymentsAsync(context, bills, cancellationToken))
            .ToLookup(static x => x.BillPayment!.BillId!.Value);

        // From a few days back, so one due then and not paid yet is still counted
        DateOnly from = today.AddDays(-BillCalculator.LateAfterDays);
        TimeZoneInfo timeZone = _timeProvider.LocalTimeZone;

        List<ForecastItem> items = [];
        foreach (Bill bill in bills.Select(static x => x.Item))
        {
            billIds.Add(bill.Id);
            List<BankTransaction> paid = [.. payments[bill.Id]];
            IReadOnlyList<BillPeriod> periods = BillCalculator.Periods(bill, paid, from, until, timeZone, today);
            items.AddRange(ForecastBills.Due(bill.Name, view.ShownAs(bill.AccountId), periods, today,
                ForecastItemKind.Bill, MovedTo(paid, view), bill.Id));
        }

        return items;
    }

    /// <summary>
    /// The account the latest of a bill's payments moved money to, as the user sees it, null when it wasn't a move
    /// or it's an account they don't see.
    /// </summary>
    /// <param name="payments">The bill's payments.</param>
    /// <param name="view">The accounts the user sees.</param>
    private static Guid? MovedTo(List<BankTransaction> payments, AccountsInView view)
    {
        if (ForecastBills.MovedTo(payments) is not { } partner || !view.Contains(partner))
        {
            return null;
        }

        return view.ShownAs(partner);
    }

    /// <summary>
    /// The standing orders and direct debits the banks list for the user's accounts that aren't a bill, as a sync
    /// makes each into one. They're worked out as the bill they'll become.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="view">The accounts the user sees.</param>
    /// <param name="today">Today where the user is.</param>
    /// <param name="until">The last day forecast.</param>
    /// <param name="billIds">Gains each standing order and direct debit's id.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<ForecastItem>> BankListedItemsAsync(FinanceTrackerContext context, AccountsInView view,
        DateOnly today, DateOnly until, HashSet<Guid> billIds, CancellationToken cancellationToken)
    {
        List<BankAccount> accounts = await context.BankAccounts.InView(view)
            .Include(static x => x.StandingOrders)
            .Include(static x => x.DirectDebits)
            .AsNoTracking()
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

        List<Guid> sourceIds = [.. accounts.SelectMany(static x =>
            x.StandingOrders.Select(static s => s.Id).Concat(x.DirectDebits.Select(static d => d.Id)))];

        if (sourceIds.Count == 0)
        {
            return [];
        }

        HashSet<Guid> billed = [.. await context.Bills.AsNoTracking()
            .Where(x => x.SourceId != null && sourceIds.Contains(x.SourceId.Value))
            .Select(static x => x.SourceId!.Value)
            .ToListAsync(cancellationToken)];

        TimeZoneInfo timeZone = _timeProvider.LocalTimeZone;
        List<ForecastItem> items = [];
        foreach (BankAccount account in accounts)
        {
            Guid accountId = view.ShownAs(account.Id);

            foreach (StandingOrder standingOrder in account.StandingOrders.Where(x => !billed.Contains(x.Id)))
            {
                billIds.Add(standingOrder.Id);
                items.AddRange(AsBill(BillSeeder.FromStandingOrder(account, standingOrder), accountId,
                    ForecastItemKind.StandingOrder, today, until, timeZone, standingOrder.Id));
            }

            foreach (DirectDebit directDebit in account.DirectDebits.Where(x => !billed.Contains(x.Id)))
            {
                billIds.Add(directDebit.Id);
                items.AddRange(AsBill(BillSeeder.FromDirectDebit(account, directDebit), accountId,
                    ForecastItemKind.DirectDebit, today, until, timeZone, directDebit.Id));
            }
        }

        return items;
    }

    /// <summary>
    /// What a standing order or direct debit not yet a bill puts in the forecast, worked out as the bill it'll become.
    /// Nothing when it's stopped.
    /// </summary>
    /// <param name="bill">The bill it'll become, null when it's stopped.</param>
    /// <param name="accountId">Its account, as the user sees it.</param>
    /// <param name="kind">Which it is.</param>
    /// <param name="today">Today where the user is.</param>
    /// <param name="until">The last day forecast.</param>
    /// <param name="timeZone">Where the user is.</param>
    /// <param name="sourceId">The standing order or direct debit.</param>
    private static IEnumerable<ForecastItem> AsBill(Bill? bill, Guid accountId, ForecastItemKind kind, DateOnly today,
        DateOnly until, TimeZoneInfo timeZone, Guid sourceId)
    {
        if (bill is null)
        {
            return [];
        }

        IReadOnlyList<BillPeriod> periods = BillCalculator.Periods(bill, [], today, until, timeZone, today);
        return ForecastBills.Due(bill.Name, accountId, periods, today, kind, movedTo: null, sourceId);
    }

    /// <summary>
    /// What's left of each budget each month from today to <paramref name="until"/>, spread over the month's days
    /// left. An overspent budget has nothing left. Each comes out of its account when it covers only one, otherwise
    /// <paramref name="spendingAccountId"/>.
    /// </summary>
    /// <param name="current">Today's period, the budget month to start from.</param>
    /// <param name="view">The accounts the user sees.</param>
    /// <param name="spendingAccountId">The account most spending comes out of, null when there's none.</param>
    /// <param name="today">Today where the user is.</param>
    /// <param name="until">The last day forecast.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<ForecastSpread>> BudgetSpreadsAsync(PayPeriod current, AccountsInView view,
        Guid? spendingAccountId, DateOnly today, DateOnly until, CancellationToken cancellationToken)
    {
        Dictionary<Guid, Budget> budgets = await _budgetsService.GetBudgetsAsync(cancellationToken)
            .ToDictionaryAsync(static x => x.Id, cancellationToken: cancellationToken);

        if (budgets.Count == 0)
        {
            return [];
        }

        List<ForecastSpread> spreads = [];
        DateOnly month = new(current.Year, current.Month, 1);

        // A month at most more than the forecast's, as a budget month can start before the calendar month
        for (int i = 0; i <= MonthsAhead + 1; i++)
        {
            BudgetMonthOverview overview =
                await _budgetsService.GetMonthAsync(month.Year, month.Month, cancellationToken);
            if (overview.Start > until)
            {
                break;
            }

            if (overview.End >= today)
            {
                spreads.AddRange(MonthSpreads(overview, budgets, view, spendingAccountId));
            }

            month = month.AddMonths(1);
        }

        return spreads;
    }

    /// <summary>
    /// What's left of each budget in a month, spread over its days.
    /// </summary>
    /// <param name="overview">The budget month.</param>
    /// <param name="budgets">The user's budgets, by id.</param>
    /// <param name="view">The accounts the user sees.</param>
    /// <param name="spendingAccountId">The account most spending comes out of, null when there's none.</param>
    private static IEnumerable<ForecastSpread> MonthSpreads(BudgetMonthOverview overview,
        Dictionary<Guid, Budget> budgets, AccountsInView view, Guid? spendingAccountId)
    {
        foreach (BudgetStatus status in overview.Budgets.Where(static x => !x.CoversNothing && x.Remaining > 0))
        {
            if (BudgetAccount(budgets.GetValueOrDefault(status.BudgetId), view, spendingAccountId) is not { } accountId)
            {
                continue;
            }

            yield return new ForecastSpread(status.Name, accountId, overview.Start, overview.End, status.Remaining,
                ForecastItemKind.Budget);
        }
    }

    /// <summary>
    /// What's left of each one-off budget running or starting by <paramref name="until"/>, spread over its days left.
    /// One running past it only has its days up to it forecast.
    /// </summary>
    /// <param name="view">The accounts the user sees.</param>
    /// <param name="spendingAccountId">The account most spending comes out of, null when there's none.</param>
    /// <param name="until">The last day forecast.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<ForecastSpread>> OneOffSpreadsAsync(AccountsInView view, Guid? spendingAccountId,
        DateOnly until, CancellationToken cancellationToken)
    {
        List<OneOffBudgetStatus> ahead =
        [
            .. (await _budgetsService.GetOneOffStatusesAsync(cancellationToken))
                .Where(static x => x.State != OneOffBudgetState.Ended && !x.CoversNothing && x.Remaining > 0)
                .Where(x => x.StartsOn <= until)
        ];
        if (ahead.Count == 0)
        {
            return [];
        }

        Dictionary<Guid, Budget> budgets = await _budgetsService.GetOneOffBudgetsAsync(cancellationToken)
            .ToDictionaryAsync(static x => x.Id, cancellationToken: cancellationToken);

        List<ForecastSpread> spreads = [];
        foreach (OneOffBudgetStatus status in ahead)
        {
            if (BudgetAccount(budgets.GetValueOrDefault(status.BudgetId), view, spendingAccountId) is { } accountId)
            {
                spreads.Add(new ForecastSpread(status.Name, accountId, status.StartsOn, status.EndsOn,
                    status.Remaining, ForecastItemKind.Budget));
            }
        }

        return spreads;
    }

    /// <summary>
    /// The account a budget's spending comes out of. That's its account when it covers only one the user sees,
    /// otherwise <paramref name="spendingAccountId"/>.
    /// </summary>
    /// <param name="budget">The budget, null when it's not among theirs.</param>
    /// <param name="view">The accounts the user sees.</param>
    /// <param name="spendingAccountId">The account most spending comes out of, null when there's none.</param>
    private static Guid? BudgetAccount(Budget? budget, AccountsInView view, Guid? spendingAccountId)
    {
        if (budget is { AccountIds: [var only] } && view.Contains(only))
        {
            return view.ShownAs(only);
        }

        return spendingAccountId;
    }

    /// <summary>
    /// The account spending most likely comes out of without pay to go by. That's the first that's neither savings
    /// nor a card, null when there's none.
    /// </summary>
    /// <param name="accounts">The accounts in view.</param>
    private static Guid? SpendingAccount(List<AccountAndTransactions> accounts)
    {
        AccountAndTransactions? spending = accounts.FirstOrDefault(static x =>
            !x.IsSavings && !AccountTypes.IsCard(x.AccountType));
        return spending?.AccountId;
    }
}
