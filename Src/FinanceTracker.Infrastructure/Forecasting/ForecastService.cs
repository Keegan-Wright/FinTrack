using FinanceTracker.Contracts.Account;
using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.Forecasting;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.PayPeriods;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Bills;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Common.Persistence;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ContractForecast = FinanceTracker.Contracts.Forecasting.CashFlowForecast;
using DomainForecast = FinanceTracker.Domain.Forecasting.CashFlowForecast;
using ForecastAccount = FinanceTracker.Domain.Forecasting.ForecastAccount;
using ForecastItemKind = FinanceTracker.Domain.Forecasting.ForecastItemKind;
using PayPeriod = FinanceTracker.Domain.PayPeriods.PayPeriod;

namespace FinanceTracker.Infrastructure.Forecasting;

/// <inheritdoc cref="IForecastService"/>
/// <remarks>
/// Gathers what <see cref="CashFlowForecaster"/> works from. That's the accounts in the user's view with their
/// balances less pending, their pay, their bills and any standing orders or direct debits that aren't bills yet,
/// what's left of their budgets each month and their payday allocation's lines moving money out. Savings goals and debts are only
/// counted through the payday allocation, as their payments are most often bills already.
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

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="accountScope">Which accounts the user sees.</param>
    /// <param name="accountService">Gives the accounts' balances less pending.</param>
    /// <param name="budgetsService">Gives the budgets and their months.</param>
    /// <param name="paydayAllocationService">Gives the payday allocation.</param>
    public ForecastService(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<ForecastService> logger,
        TimeProvider timeProvider, IAccountScope accountScope, IAccountService accountService,
        IBudgetsService budgetsService, IPaydayAllocationService paydayAllocationService)
        : base(currentUser, financeTrackerContextFactory, logger)
    {
        _timeProvider = timeProvider;
        _accountScope = accountScope;
        _accountService = accountService;
        _budgetsService = budgetsService;
        _paydayAllocationService = paydayAllocationService;
    }

    /// <inheritdoc/>
    public async Task<ContractForecast> GetForecastAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        DateOnly today = _timeProvider.Today;
        DateOnly until = today.AddMonths(MonthsAhead);
        AccountsInView view = await _accountScope.ResolveAsync(context, cancellationToken);

        List<AccountAndTransactions> accounts = await _accountService
            .GetAccountsAndMostRecentTransactionsAsync(0, cancellationToken)
            .ToListAsync(cancellationToken);

        List<ForecastAccount> followed = [.. accounts.Select(static x =>
            new ForecastAccount(x.AccountId, x.AccountName, x.BalanceAfterPending, AccountTypes.IsSavings(x.AccountType)))];

        PaySchedule? schedule = await context.PaySchedules.OwnedBy(UserId).AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);

        PayCalendar calendar = schedule?.Calendar(today) ?? PayCalendar.CalendarMonths;
        IReadOnlyList<DateOnly> paydays = ForecastPaydays.After(calendar, today, until);
        Guid? payAccountId = PayAccount(schedule, view, paydays);

        List<ForecastItem> items = [];
        items.AddRange(PayItems(schedule, view, paydays));
        items.AddRange(await BillItemsAsync(context, view, today, until, cancellationToken));
        items.AddRange(await BankListedItemsAsync(context, view, today, until, cancellationToken));
        items.AddRange(ForecastPaydaySplit.Items(
            await _paydayAllocationService.GetAllocationAsync(cancellationToken), paydays, today));

        Guid? spendingAccountId = payAccountId ?? SpendingAccount(accounts);

        List<ForecastSpread> spreads =
            await BudgetSpreadsAsync(calendar.Containing(today), view, spendingAccountId, today, until,
                cancellationToken);

        DateOnly? nextPayday = paydays.Count > 0 ? paydays[0] : null;

        DomainForecast forecast = CashFlowForecaster.Forecast(new ForecastInputs(today, until, nextPayday, followed,
            items, spreads));

        return ForecastMapper.ToContract(forecast, followed);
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
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<ForecastItem>> BillItemsAsync(FinanceTrackerContext context, AccountsInView view,
        DateOnly today, DateOnly until, CancellationToken cancellationToken)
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
            List<BankTransaction> paid = [.. payments[bill.Id]];
            IReadOnlyList<BillPeriod> periods = BillCalculator.Periods(bill, paid, from, until, timeZone, today);
            items.AddRange(ForecastBills.Due(bill.Name, view.ShownAs(bill.AccountId), periods, today,
                ForecastItemKind.Bill, MovedTo(paid, view)));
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
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<ForecastItem>> BankListedItemsAsync(FinanceTrackerContext context, AccountsInView view,
        DateOnly today, DateOnly until, CancellationToken cancellationToken)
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
                items.AddRange(AsBill(BillSeeder.FromStandingOrder(account, standingOrder), accountId,
                    ForecastItemKind.StandingOrder, today, until, timeZone));
            }

            foreach (DirectDebit directDebit in account.DirectDebits.Where(x => !billed.Contains(x.Id)))
            {
                items.AddRange(AsBill(BillSeeder.FromDirectDebit(account, directDebit), accountId,
                    ForecastItemKind.DirectDebit, today, until, timeZone));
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
    private static IEnumerable<ForecastItem> AsBill(Bill? bill, Guid accountId, ForecastItemKind kind, DateOnly today,
        DateOnly until, TimeZoneInfo timeZone)
    {
        if (bill is null)
        {
            return [];
        }

        IReadOnlyList<BillPeriod> periods = BillCalculator.Periods(bill, [], today, until, timeZone, today);
        return ForecastBills.Due(bill.Name, accountId, periods, today, kind, movedTo: null);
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
            !AccountTypes.IsSavings(x.AccountType) && !AccountTypes.IsCard(x.AccountType));
        return spending?.AccountId;
    }
}
