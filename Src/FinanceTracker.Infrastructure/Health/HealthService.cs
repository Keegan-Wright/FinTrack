using System.Globalization;
using FinanceTracker.Contracts.Account;
using FinanceTracker.Contracts.Health;
using FinanceTracker.Contracts.Household;
using FinanceTracker.Contracts.Money;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Classifications;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.PayPeriods;
using FinanceTracker.Domain.Reviews;
using FinanceTracker.Domain.SavingsGoals;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Common.Persistence;
using FinanceTracker.Infrastructure.PayPeriods;
using FinanceTracker.Infrastructure.Reports;
using FinanceTracker.Infrastructure.Reviews;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Infrastructure.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.Health;

/// <inheritdoc cref="IHealthService"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IHealthService>]
public sealed class HealthService : ServiceBase<HealthService>, IHealthService
{
    /// <summary>
    /// How many months are shown.
    /// </summary>
    public const int MonthsShown = 12;

    /// <summary>
    /// How many months are read, those shown and the 6 before for the averages pointers look back over.
    /// </summary>
    private const int MonthsRead = MonthsShown + CategoryTrends.EarlierPeriods;

    private readonly TimeProvider _timeProvider;
    private readonly IAccountScope _accountScope;
    private readonly IAccountService _accountService;
    private readonly INetWorthService _netWorthService;
    private readonly IHouseholdMemberService _householdMemberService;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">Today, and where the user is.</param>
    /// <param name="accountScope">Which accounts the user sees.</param>
    /// <param name="accountService">The accounts, their types and balances.</param>
    /// <param name="netWorthService">Each account's closing balances.</param>
    /// <param name="householdMemberService">The household's income.</param>
    public HealthService(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<HealthService> logger,
        TimeProvider timeProvider, IAccountScope accountScope, IAccountService accountService,
        INetWorthService netWorthService, IHouseholdMemberService householdMemberService)
        : base(currentUser, financeTrackerContextFactory, logger)
    {
        _householdMemberService = householdMemberService;
        _timeProvider = timeProvider;
        _accountScope = accountScope;
        _accountService = accountService;
        _netWorthService = netWorthService;
    }

    /// <inheritdoc/>
    public async Task<HealthFigures> GetHealthAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        TimeZoneInfo timeZone = _timeProvider.LocalTimeZone;
        AccountsInView view = await _accountScope.ResolveAsync(context, cancellationToken);

        PayCalendar calendar =
            await PayCalendars.ForUserAsync(context, UserId, _timeProvider.Today, cancellationToken);

        List<PayPeriod> periods = MonthsToRead(calendar);

        List<AccountAndTransactions> accounts = await _accountService
            .GetAccountsAndMostRecentTransactionsAsync(0, cancellationToken)
            .ToListAsync(cancellationToken);

        // Money isn't converted, so an account in another currency can't be added in
        List<Guid> easyAccessIds = accounts
            .Where(static x => !AccountTypes.IsCard(x.AccountType) &&
                               AppCurrency.IsApps(x.Currency, CultureInfo.CurrentCulture))
            .Select(static x => x.AccountId)
            .ToList();

        decimal easyAccessNow = accounts
            .Where(x => easyAccessIds.Contains(x.AccountId))
            .Sum(static x => x.BalanceAfterPending);

        List<ITransactionFacts> transactions = await ReadAsync(context, view, periods, timeZone, cancellationToken);

        HealthLinks links = new(accounts.Where(static x => x.IsSavings).Select(static x => x.AccountId).ToHashSet(),
            await BillPaymentIdsAsync(context, view, cancellationToken),
            await DebtPaymentIdsAsync(context, view, cancellationToken));

        Dictionary<Guid, TagGroup> groups = await TagGroups.LoadAsync(context, view, cancellationToken);

        Dictionary<Guid, decimal> intoGoals =
            await IntoGoalsAsync(context, transactions, links, timeZone, cancellationToken);

        Dictionary<PayPeriod, HealthMonthSums> sums =
            HealthSums.ByPeriod(transactions, links, groups, intoGoals, calendar, timeZone);

        HouseholdIncome householdIncome = await _householdMemberService.GetHouseholdIncomeAsync(cancellationToken);
        decimal? knownIncome = KnownIncome(householdIncome);
        List<PayPeriod> withHistory = FromTheFirstTransaction(periods, sums);

        if (withHistory.Count == 0)
        {
            return new HealthFigures
            {
                EasyAccessNow = easyAccessNow,
                RunwayByNeeds = groups.Count > 0,
                HouseholdIncome = knownIncome,
                IncomeIsJustYou = householdIncome.IsJustYou
            };
        }

        Dictionary<PayPeriod, decimal> easyAccess =
            await EasyAccessAsync(withHistory, easyAccessIds, cancellationToken);

        List<HealthMonth> months =
            HealthSums.Months(withHistory, sums, easyAccess, groups.Count > 0, knownIncome ?? 0m);

        decimal? runwayNow = HealthSums.Runway(easyAccessNow, months[^1].SpendingAverage);

        Dictionary<Guid, string> customTags = await TagNames.LoadAsync(context, view, cancellationToken);

        Dictionary<PayPeriod, Dictionary<string, decimal>> spending = CategorySpending.ByPeriod(
            transactions.Where(static x => x.CountsAsIncomeOrSpending), customTags, calendar, timeZone);

        return new HealthFigures
        {
            Months = [.. months.TakeLast(MonthsShown)],
            EasyAccessNow = easyAccessNow,
            RunwayNow = runwayNow,
            RunwayByNeeds = groups.Count > 0,
            HouseholdIncome = knownIncome,
            IncomeIsJustYou = householdIncome.IsJustYou,
            RunwayWithIncome = RunwayWithIncome(easyAccessNow, months[^1].SpendingAverage, knownIncome),
            Pointers = HealthPointers.For(months, runwayNow, withHistory, spending)
        };
    }

    /// <summary>
    /// How many months the money to hand lasts while the income keeps coming in, null when the income isn't known or
    /// covers the spending.
    /// </summary>
    /// <param name="easyAccessNow">What could be got at today.</param>
    /// <param name="spendingAverage">What's spent a month.</param>
    /// <param name="income">The household's monthly income, null when no one's is known.</param>
    private static decimal? RunwayWithIncome(decimal easyAccessNow, decimal spendingAverage, decimal? income)
    {
        if (income is not { } monthly)
        {
            return null;
        }

        return HealthSums.Runway(easyAccessNow, spendingAverage - monthly);
    }

    /// <summary>
    /// The household's monthly income, null when no one's is known.
    /// </summary>
    /// <param name="householdIncome">The household's income.</param>
    private static decimal? KnownIncome(HouseholdIncome householdIncome)
    {
        if (!householdIncome.IsKnown)
        {
            return null;
        }

        return householdIncome.Monthly;
    }

    /// <summary>
    /// The month just ended and the ones before it that are read, oldest first.
    /// </summary>
    private List<PayPeriod> MonthsToRead(PayCalendar calendar)
    {
        PayPeriod last = ReviewPeriods.Before(calendar, calendar.Containing(_timeProvider.Today), 1)[0];
        List<PayPeriod> periods = ReviewPeriods.Before(calendar, last, MonthsRead - 1);
        periods.Reverse();
        periods.Add(last);

        return periods;
    }

    /// <summary>
    /// The months from the first with a transaction on.
    /// </summary>
    private static List<PayPeriod> FromTheFirstTransaction(List<PayPeriod> periods,
        Dictionary<PayPeriod, HealthMonthSums> sums) =>
        periods.SkipWhile(x => sums.GetValueOrDefault(x) is not { HasTransactions: true }).ToList();

    /// <summary>
    /// The transactions in view in <paramref name="periods"/>, transfers included, with only the columns needed.
    /// </summary>
    private static async Task<List<ITransactionFacts>> ReadAsync(FinanceTrackerContext context, AccountsInView view,
        List<PayPeriod> periods, TimeZoneInfo timeZone, CancellationToken cancellationToken)
    {
        DateTime from = ReviewPeriods.StartOfDayUtc(periods[0].Start, timeZone);
        DateTime to = ReviewPeriods.StartOfDayUtc(periods[^1].End.AddDays(1), timeZone);

        // Dates are encrypted, so the day index narrows the read and the exact months are kept after decryption
        List<TransactionFacts> read = await TransactionFacts
            .Read(context.BankTransactions.InView(view).WhereEncryptedDayBetween(x => x.OccurredAt, from, to,
                context))
            .ToListAsync(cancellationToken);

        DateOnly first = periods[0].Start;
        DateOnly last = periods[^1].End;

        return read
            .Where(static x => AppCurrency.IsApps(x.Currency, CultureInfo.CurrentCulture))
            .Where(x => x.OccurredAt.LocalDayIn(timeZone) >= first && x.OccurredAt.LocalDayIn(timeZone) <= last)
            .Cast<ITransactionFacts>()
            .ToList();
    }

    /// <summary>
    /// The transactions in view that pay a bill.
    /// </summary>
    private static async Task<HashSet<Guid>> BillPaymentIdsAsync(FinanceTrackerContext context, AccountsInView view,
        CancellationToken cancellationToken) =>
        (await context.BankTransactions.InView(view)
            .Where(static x => x.BillPayment != null && x.BillPayment.BillId != null)
            .Select(static x => x.Id)
            .ToListAsync(cancellationToken)).ToHashSet();

    /// <summary>
    /// The transactions in view that pay a debt.
    /// </summary>
    private static async Task<HashSet<Guid>> DebtPaymentIdsAsync(FinanceTrackerContext context, AccountsInView view,
        CancellationToken cancellationToken) =>
        (await context.BankTransactions.InView(view)
            .Where(static x => x.DebtPayment != null && x.DebtPayment.DebtId != null)
            .Select(static x => x.Id)
            .ToListAsync(cancellationToken)).ToHashSet();

    /// <summary>
    /// What each transaction puts into the user's goals that track tags, by id.
    /// </summary>
    private async Task<Dictionary<Guid, decimal>> IntoGoalsAsync(FinanceTrackerContext context,
        List<ITransactionFacts> transactions, HealthLinks links, TimeZoneInfo timeZone,
        CancellationToken cancellationToken)
    {
        List<SavingsGoal> goals = await context.SavingsGoals.OwnedBy(UserId).AsNoTracking()
            .ToListAsync(cancellationToken);

        Dictionary<Guid, decimal> intoGoals = [];

        foreach (SavingsGoal goal in goals)
        {
            foreach ((Guid id, decimal amount) in SavedAmounts.IntoGoal(goal, transactions, links.SavingsAccountIds,
                         timeZone))
            {
                intoGoals[id] = intoGoals.GetValueOrDefault(id) + amount;
            }
        }

        return intoGoals;
    }

    /// <summary>
    /// What could be got at at each month's end, the closing balances of the accounts that aren't cards.
    /// </summary>
    private async Task<Dictionary<PayPeriod, decimal>> EasyAccessAsync(List<PayPeriod> periods,
        List<Guid> easyAccessIds, CancellationToken cancellationToken)
    {
        List<AccountBalanceHistory> histories = await _netWorthService
            .GetBalanceHistoriesAsync(periods[0].Start, cancellationToken)
            .Where(x => easyAccessIds.Contains(x.AccountId))
            .ToListAsync(cancellationToken);

        return periods.ToDictionary(static x => x,
            x => histories.Sum(history => ReviewFigures.AmountAt(history.Points, x.End) ?? 0m));
    }
}
