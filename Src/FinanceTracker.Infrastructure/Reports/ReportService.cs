using System.Globalization;
using System.Runtime.CompilerServices;
using FinanceTracker.Contracts.Money;
using FinanceTracker.Contracts.Places;
using FinanceTracker.Contracts.Reports.Account;
using FinanceTracker.Contracts.Reports.Calendar;
using FinanceTracker.Contracts.Reports.Category;
using FinanceTracker.Contracts.Reports.Compare;
using FinanceTracker.Contracts.Reports.Groups;
using FinanceTracker.Contracts.Reports.Inflation;
using FinanceTracker.Contracts.Reports.SpentInTimePeriod;
using FinanceTracker.Contracts.Reports.Trends;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.Classifications;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.PayPeriods;
using FinanceTracker.Domain.Places;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Bills;
using FinanceTracker.Infrastructure.Classification;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.PayPeriods;
using FinanceTracker.Infrastructure.Places;
using FinanceTracker.Infrastructure.Reviews;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Infrastructure.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.Reports;

/// <inheritdoc cref="IReportService"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IReportService>]
public class ReportService : ServiceBase<ReportService>, IReportService
{
    private readonly TimeProvider _timeProvider;

    private readonly IAccountScope _accountScope;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="accountScope">Which accounts the user can see and change.</param>
    public ReportService(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory,
        ILogger<ReportService> logger, TimeProvider timeProvider, IAccountScope accountScope)
        : base(currentUser, financeTrackerContextFactory, logger)
    {
        _timeProvider = timeProvider;
        _accountScope = accountScope;
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<SpentInTimePeriodReport> GetSpentInTimePeriodReportAsync(
        FilterTransactions request, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        (List<ITransactionFacts> openBankingTransactions, Dictionary<Guid, string> customTags) =
            await GetTransactionsForReportAsync(request, context, cancellationToken);

        PayCalendar calendar =
            await PayCalendars.ForUserAsync(context, UserId, _timeProvider.Today, cancellationToken);

        List<ReportAmount> amounts = openBankingTransactions
            .Select(x => Matching(x, request.Tags, customTags))
            .ToList();

        if (amounts.Count == 0)
        {
            yield break;
        }

        SpentInTimePeriodReport rsp = new()
        {
            TotalIn = TotalIn(amounts), TotalOut = TotalOut(amounts), TotalTransactions = amounts.Count
        };

        foreach (ReportYear year in ReportPeriods.Group(amounts, calendar, _timeProvider.LocalTimeZone))
        {
            SpentInTimePeriodReportYearlyBreakdown yearGrp = new()
            {
                Year = year.Year,
                TotalIn = TotalIn(year.Amounts),
                TotalOut = TotalOut(year.Amounts),
                TotalTransactions = year.Amounts.Count
            };

            foreach (ReportMonth month in year.Months)
            {
                SpentInTimePeriodReportMonthlyBreakdown monthGrp = new()
                {
                    MonthNumber = month.Month,
                    Start = month.Period.Start,
                    End = month.Period.End,
                    TotalIn = TotalIn(month.Amounts),
                    TotalOut = TotalOut(month.Amounts),
                    TotalTransactions = month.Amounts.Count
                };

                foreach (ReportDay day in month.Days)
                {
                    monthGrp.DailyBreakdown.Add(new SpentInTimePeriodReportDailyBreakdown
                    {
                        Day = day.Date.Day,
                        Date = day.Date,
                        TotalIn = TotalIn(day.Amounts),
                        TotalOut = TotalOut(day.Amounts),
                        TotalTransactions = day.Amounts.Count
                    });
                }

                yearGrp.MonthlyBreakdown.Add(monthGrp);
            }

            rsp.YearlyBreakdown.Add(yearGrp);
        }

        yield return rsp;
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<SpentInCategoryReport> GetCategoryBreakdownReportAsync(
        FilterTransactions request, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        (List<ITransactionFacts> openBankingTransactions, Dictionary<Guid, string> customTags) =
            await GetTransactionsForReportAsync(request, context, cancellationToken);

        PayCalendar calendar =
            await PayCalendars.ForUserAsync(context, UserId, _timeProvider.Today, cancellationToken);

        IEnumerable<string> distinctClassifications = openBankingTransactions
            .SelectMany(x => TransactionCriteria.GetTags(x, customTags)).Distinct();

        foreach (string classification in distinctClassifications)
        {
            List<ReportAmount> tagged = openBankingTransactions
                .Where(x => TransactionCriteria.GetTags(x, customTags).Contains(classification))
                .Select(x => Matching(x, [classification], customTags))
                .ToList();

            SpentInCategoryReport rsp = new()
            {
                TotalIn = TotalIn(tagged),
                TotalOut = TotalOut(tagged),
                TotalTransactions = tagged.Count,
                Category = classification
            };

            foreach (ReportYear year in ReportPeriods.Group(tagged, calendar, _timeProvider.LocalTimeZone))
            {
                SpentInCategoryReportYearlyBreakdown yearGrp = new()
                {
                    Year = year.Year,
                    TotalIn = TotalIn(year.Amounts),
                    TotalOut = TotalOut(year.Amounts),
                    TotalTransactions = year.Amounts.Count
                };

                foreach (ReportMonth month in year.Months)
                {
                    SpentInCategoryReportMonthlyBreakdown monthGrp = new()
                    {
                        MonthNumber = month.Month,
                        Start = month.Period.Start,
                        End = month.Period.End,
                        TotalIn = TotalIn(month.Amounts),
                        TotalOut = TotalOut(month.Amounts),
                        TotalTransactions = month.Amounts.Count
                    };

                    foreach (ReportDay day in month.Days)
                    {
                        monthGrp.DailyBreakdown.Add(new SpentInCategoryReportDailyBreakdown
                        {
                            Day = day.Date.Day,
                            Date = day.Date,
                            TotalIn = TotalIn(day.Amounts),
                            TotalOut = TotalOut(day.Amounts),
                            TotalTransactions = day.Amounts.Count
                        });
                    }

                    yearGrp.MonthlyBreakdown.Add(monthGrp);
                }

                rsp.YearlyBreakdown.Add(yearGrp);
            }

            yield return rsp;
        }
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<SpentInAccountReport> GetAccountBreakdownReportAsync(
        FilterTransactions request, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        (List<ITransactionFacts> openBankingTransactions, Dictionary<Guid, string> customTags) =
            await GetTransactionsForReportAsync(request, context, cancellationToken, includeTransfers: true);

        PayCalendar calendar =
            await PayCalendars.ForUserAsync(context, UserId, _timeProvider.Today, cancellationToken);

        AccountsInView view = await _accountScope.ResolveAsync(context, cancellationToken);

        Dictionary<Guid, string> accountNames = await context.BankAccounts.InView(view)
            .ToDictionaryAsync(static x => x.Id, static x => x.DisplayName, cancellationToken);

        // A hidden copy's transactions filling a joint account's gap count as the shown copy's
        List<ReportAmount> amounts = openBankingTransactions
            .Select(x => Matching(x, request.Tags, customTags) with { AccountId = view.ShownAs(x.AccountId) })
            .ToList();

        // By id, display names aren't unique across providers
        foreach (IGrouping<Guid, ReportAmount> accountGrouping in amounts.GroupBy(static x => x.AccountId))
        {
            SpentInAccountReport rsp = new()
            {
                TotalIn = TotalIn(accountGrouping),
                TotalOut = TotalOut(accountGrouping),
                TotalTransactions = accountGrouping.Count(),
                AccountId = accountGrouping.Key,
                AccountName = accountNames[accountGrouping.Key]
            };

            IReadOnlyList<ReportYear> years =
                ReportPeriods.Group(accountGrouping, calendar, _timeProvider.LocalTimeZone);

            foreach (ReportYear year in years)
            {
                SpentInAccountReportYearlyBreakdown yearGrp = new()
                {
                    Year = year.Year,
                    TotalIn = TotalIn(year.Amounts),
                    TotalOut = TotalOut(year.Amounts),
                    TotalTransactions = year.Amounts.Count
                };

                foreach (ReportMonth month in year.Months)
                {
                    SpentInAccountReportMonthlyBreakdown monthGrp = new()
                    {
                        MonthNumber = month.Month,
                        Start = month.Period.Start,
                        End = month.Period.End,
                        TotalIn = TotalIn(month.Amounts),
                        TotalOut = TotalOut(month.Amounts),
                        TotalTransactions = month.Amounts.Count
                    };

                    foreach (ReportDay day in month.Days)
                    {
                        monthGrp.DailyBreakdown.Add(new SpentInAccountReportDailyBreakdown
                        {
                            Day = day.Date.Day,
                            Date = day.Date,
                            TotalIn = TotalIn(day.Amounts),
                            TotalOut = TotalOut(day.Amounts),
                            TotalTransactions = day.Amounts.Count
                        });
                    }

                    yearGrp.MonthlyBreakdown.Add(monthGrp);
                }

                rsp.YearlyBreakdown.Add(yearGrp);
            }

            yield return rsp;
        }
    }

    /// <inheritdoc/>
    public async Task<TagGroupReport> GetTagGroupReportAsync(FilterTransactions request,
        CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // Transfers kept, as money moved into savings counts towards it
        (List<ITransactionFacts> transactions, _) =
            await GetTransactionsForReportAsync(request, context, cancellationToken, includeTransfers: true);

        PayCalendar calendar =
            await PayCalendars.ForUserAsync(context, UserId, _timeProvider.Today, cancellationToken);

        AccountsInView view = await _accountScope.ResolveAsync(context, cancellationToken);

        Dictionary<Guid, TagGroup> groups = await TagGroups.LoadAsync(context, view, cancellationToken);

        return new TagGroupReport
        {
            Split = await TagGroupSplits.ReadAsync(context, UserId, cancellationToken),
            HasGroupedTags = groups.Count > 0,
            Months = TagGroupSums.Months(transactions, groups, calendar, _timeProvider.LocalTimeZone)
        };
    }

    /// <inheritdoc/>
    public async Task<CategoryTrendsReport> GetCategoryTrendsAsync(TrendCategories request,
        CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        TimeZoneInfo timeZone = _timeProvider.LocalTimeZone;

        PayCalendar calendar =
            await PayCalendars.ForUserAsync(context, UserId, _timeProvider.Today, cancellationToken);

        PayPeriod last = ReportRange.Last(request.Filters, calendar, timeZone, _timeProvider.Today);

        (List<ITransactionFacts> transactions, Dictionary<Guid, string> customTags) =
            await GetTransactionsForReportAsync(ReportRange.ToRead(request.Filters, last, timeZone), context,
                cancellationToken);

        List<PayPeriod> months = ReportRange.Months(request.Filters, last, transactions, calendar, timeZone);

        return CategoryTrendLines.Build(months,
            CategorySpending.ByPeriod(transactions, customTags, calendar, timeZone), request.AverageMonths);
    }

    /// <inheritdoc/>
    public async Task<CategoryComparison> GetCategoryComparisonAsync(CompareCategories request,
        CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        TimeZoneInfo timeZone = _timeProvider.LocalTimeZone;

        PayCalendar calendar =
            await PayCalendars.ForUserAsync(context, UserId, _timeProvider.Today, cancellationToken);

        PayPeriod last = ReportRange.Last(request.Filters, calendar, timeZone, _timeProvider.Today);

        (List<ITransactionFacts> transactions, Dictionary<Guid, string> customTags) =
            await GetTransactionsForReportAsync(ReportRange.ToRead(request.Filters, last, timeZone), context,
                cancellationToken);

        List<PayPeriod> months = ReportRange.Months(request.Filters, last, transactions, calendar, timeZone);

        PayPeriod month = CategoryComparisons.Month(months, request.Month);
        PayPeriod? against = CategoryComparisons.Against(months, month, request.AgainstMonth);

        // Only the two months, not the ones between
        List<ITransactionFacts> inEither = transactions
            .Where(x => IsIn(x, month, timeZone) || (against is { } other && IsIn(x, other, timeZone)))
            .ToList();

        return CategoryComparisons.Build(months, month, against,
            CategorySpending.ByPeriod(inEither, customTags, calendar, timeZone),
            CategorySpending.TotalByPeriod(inEither, request.Filters.Tags, customTags, calendar, timeZone));
    }

    /// <inheritdoc/>
    public async Task<PlacesReport> GetPlacesAsync(FilterTransactions request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        TimeZoneInfo timeZone = _timeProvider.LocalTimeZone;

        PayCalendar calendar =
            await PayCalendars.ForUserAsync(context, UserId, _timeProvider.Today, cancellationToken);

        PayPeriod last = ReportRange.Last(request, calendar, timeZone, _timeProvider.Today);

        (List<ITransactionFacts> transactions, Dictionary<Guid, string> customTags) =
            await GetTransactionsForReportAsync(ReportRange.ToRead(request, last, timeZone), context,
                cancellationToken);

        List<PayPeriod> months = ReportRange.Months(request, last, transactions, calendar, timeZone);

        AccountsInView view = await _accountScope.ResolveAsync(context, cancellationToken);
        PlaceNamer namer = await PlaceBooks.ForUserAsync(context, UserId, cancellationToken);

        return PlaceSums.Build(months, Spending(transactions, request.Tags, customTags, view, timeZone), namer);
    }

    /// <inheritdoc/>
    public async Task<SpendingCalendar> GetSpendingCalendarAsync(FilterTransactions request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        TimeZoneInfo timeZone = _timeProvider.LocalTimeZone;
        DateOnly today = _timeProvider.Today;
        PayCalendar calendar = await PayCalendars.ForUserAsync(context, UserId, today, cancellationToken);

        (List<ITransactionFacts> transactions, Dictionary<Guid, string> customTags) =
            await GetTransactionsForReportAsync(request, context, cancellationToken);

        DateOnly? firstDay = null;

        if (transactions.Count > 0)
        {
            firstDay = transactions.Min(static x => x.OccurredAt).LocalDayIn(timeZone);
        }

        List<(DateOnly Day, decimal Spent)> spending = [];

        foreach (ITransactionFacts transaction in transactions)
        {
            decimal amount = Matching(transaction, request.Tags, customTags).Amount;

            if (decimal.IsNegative(amount))
            {
                spending.Add((transaction.OccurredAt.LocalDayIn(timeZone), -amount));
            }
        }

        return SpendingCalendars.Build(request, spending, firstDay, calendar, today, timeZone);
    }

    /// <inheritdoc/>
    public async Task<InflationReport> GetInflationAsync(FilterTransactions request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        TimeZoneInfo timeZone = _timeProvider.LocalTimeZone;
        DateOnly today = _timeProvider.Today;
        PayCalendar calendar = await PayCalendars.ForUserAsync(context, UserId, today, cancellationToken);

        // Read from the first transaction, as the history decides what can be compared
        DateOnly last = InflationPeriods.LastDay(request, calendar, timeZone, today);
        DateTime end = ReviewPeriods.StartOfDayUtc(last.AddDays(1), timeZone).AddTicks(-1);

        (List<ITransactionFacts> transactions, Dictionary<Guid, string> customTags) =
            await GetTransactionsForReportAsync(ReportFilters.Between(request, from: null, end), context,
                cancellationToken);

        List<ITransactionFacts> history = transactions;

        if (ReportFilters.PicksTransactions(request))
        {
            (history, _) = await GetTransactionsForReportAsync(ReportFilters.AccountsOnly(request, end), context,
                cancellationToken);
        }

        DateOnly? historyFrom = null;

        if (history.Count > 0)
        {
            historyFrom = history.Min(static x => x.OccurredAt).LocalDayIn(timeZone);
        }

        InflationPeriods periods = InflationPeriods.Choose(request, last, historyFrom, calendar, timeZone);

        if (!periods.HasHistory)
        {
            return new InflationReport
            {
                From = periods.From,
                To = periods.To,
                HistoryFrom = historyFrom,
                MonthsCompared = periods.MonthsCompared
            };
        }

        AccountsInView view = await _accountScope.ResolveAsync(context, cancellationToken);

        List<BillPaymentHistory> histories =
            await BillHistoriesAsync(context, view, transactions, timeZone, cancellationToken);

        InflationBills bills = InflationBills.Build(histories, periods);

        // A bill's payments are in its own figure, so they aren't visits
        HashSet<Guid> payBills = histories.SelectMany(static x => x.TransactionIds).ToHashSet();
        PlaceNamer namer = await PlaceBooks.ForUserAsync(context, UserId, cancellationToken);

        List<PlaceSpend> visits = Spending(transactions.Where(x => !payBills.Contains(x.Id)), request.Tags,
            customTags, view, timeZone).ToList();

        InflationPlaces places = InflationPlaces.Build(visits, namer, periods);

        InflationTags tags = InflationTags.Build(transactions, request.Tags, customTags, periods, timeZone);

        return new InflationReport
        {
            From = periods.From,
            To = periods.To,
            EarlierFrom = periods.EarlierFrom,
            EarlierTo = periods.EarlierTo,
            HistoryFrom = historyFrom,
            MonthsCompared = periods.MonthsCompared,
            Bills = bills.Headline,
            BillPrices = bills.Compared,
            NewBills = bills.New,
            EndedBills = bills.Ended,
            Places = places.Headline,
            PlacePrices = places.Compared,
            Tags = tags.Headline,
            TagSpending = tags.Compared
        };
    }

    /// <summary>
    /// The bills in view with what was paid on each, among <paramref name="transactions"/>.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="view">The accounts in view.</param>
    /// <param name="transactions">The transactions that match the filters.</param>
    /// <param name="timeZone">Where the user is.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<BillPaymentHistory>> BillHistoriesAsync(FinanceTrackerContext context,
        AccountsInView view, List<ITransactionFacts> transactions, TimeZoneInfo timeZone,
        CancellationToken cancellationToken)
    {
        List<VisibleItem<Bill>> visible = await SharedBills.ForAsync(context, UserId, view, cancellationToken);

        List<Bill> bills = visible
            .Where(x => HouseholdBelonging.IsInView(x.Item, view, x.IsOwn))
            .Select(static x => x.Item)
            .ToList();

        if (bills.Count == 0)
        {
            return [];
        }

        // Those linked to a bill, and those on the bills' accounts that might have paid one before it started
        List<Guid> accountIds = bills.Select(static x => x.AccountId).Distinct().ToList();

        Dictionary<Guid, BillLink> links = await context.BankTransactions.InView(view)
            .Where(x => x.BillPayment != null || accountIds.Contains(x.AccountId))
            .Select(static x => new BillLink(x.Id, x.BillPayment != null,
                x.BillPayment == null ? null : x.BillPayment.BillId, x.Metadata.MerchantName,
                x.Metadata.CounterPartyPreferredName))
            .ToDictionaryAsync(static x => x.TransactionId, cancellationToken);

        return BillPaymentHistory.Build(bills, transactions, links, timeZone);
    }

    /// <summary>
    /// What was spent, and where, for the Places report. Money moved to an account the user can't see isn't spent at
    /// a place, and its description is its owner's to see.
    /// </summary>
    /// <param name="transactions">The transactions.</param>
    /// <param name="tags">The tags the filters are about.</param>
    /// <param name="customTags">The user's tag names, by id.</param>
    /// <param name="view">The accounts in view.</param>
    /// <param name="timeZone">Where the user is.</param>
    private static IEnumerable<PlaceSpend> Spending(IEnumerable<ITransactionFacts> transactions,
        IReadOnlyCollection<string>? tags, IReadOnlyDictionary<Guid, string> customTags, AccountsInView view,
        TimeZoneInfo timeZone)
    {
        foreach (ITransactionFacts transaction in transactions)
        {
            if (view.IsPrivateTransfer(transaction) || view.IsPossiblePrivateTransfer(transaction))
            {
                continue;
            }

            decimal amount = Matching(transaction, tags, customTags).Amount;

            if (!decimal.IsNegative(amount))
            {
                continue;
            }

            yield return new PlaceSpend(transaction.Description, transaction.OccurredAt.LocalDayIn(timeZone),
                -amount);
        }
    }

    /// <summary>
    /// Whether <paramref name="transaction"/> happened in <paramref name="period"/> where the user is.
    /// </summary>
    private static bool IsIn(ITransactionFacts transaction, PayPeriod period, TimeZoneInfo timeZone) =>
        period.Contains(transaction.OccurredAt.LocalDayIn(timeZone));

    /// <summary>
    /// What <paramref name="transaction"/> adds to a report about <paramref name="tags"/>, all of it when there are
    /// none. The bank's classifications are on the whole of it, as are the user's tags unless it's split, then only
    /// the parts with one of them count.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="tags">The tags the report is about.</param>
    /// <param name="customTags">The user's tag names, by id.</param>
    internal static ReportAmount Matching(ITransactionFacts transaction, IReadOnlyCollection<string>? tags,
        IReadOnlyDictionary<Guid, string> customTags)
    {
        ReportAmount whole = new(transaction.AccountId, transaction.OccurredAt, transaction.Amount);

        if (tags is not { Count: > 0 } || !transaction.IsSplit ||
            transaction.VisibleProviderClassifications.Any(tags.Contains))
        {
            return whole;
        }

        decimal parts = transaction.Splits
            .Where(x => x.TagId is { } tagId && customTags.GetValueOrDefault(tagId) is { } tag && tags.Contains(tag))
            .Sum(static x => x.Amount);

        return whole with { Amount = parts };
    }

    /// <summary>
    /// The money in, 0 or more.
    /// </summary>
    /// <param name="amounts">The amounts.</param>
    private static decimal TotalIn(IEnumerable<ReportAmount> amounts) =>
        amounts.Where(static x => !decimal.IsNegative(x.Amount)).Sum(static x => x.Amount);

    /// <summary>
    /// The money out, 0 or less.
    /// </summary>
    /// <param name="amounts">The amounts.</param>
    private static decimal TotalOut(IEnumerable<ReportAmount> amounts) =>
        amounts.Where(static x => decimal.IsNegative(x.Amount)).Sum(static x => x.Amount);

    /// <param name="request">The filters.</param>
    /// <param name="context">The context to read through.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <param name="includeTransfers">Whether transfers between the user's own accounts or within their household are
    /// kept, for the account breakdown, which shows an account's own money in and out. The other reports are income
    /// and spending, so leave them out.</param>
    private async Task<(List<ITransactionFacts> Transactions, Dictionary<Guid, string> CustomTags)>
        GetTransactionsForReportAsync(FilterTransactions request, FinanceTrackerContext context,
            CancellationToken cancellationToken, bool includeTransfers = false)
    {
        AccountsInView view = await _accountScope.ResolveAsync(context, cancellationToken);

        TransactionCriteria criteria = await TransactionCriteria.From(request)
            .WithSavingsGoalsAsync(context, UserId, _timeProvider.LocalTimeZone, cancellationToken);

        criteria = await criteria.WithDocumentTextsAsync(context, view, cancellationToken);

        // A shared transaction's tags are its owner's, so theirs are named too
        Dictionary<Guid, string> customTags = await TagNames.LoadAsync(context, view, cancellationToken);

        // Only the columns reports need, so the rest aren't decrypted. Category and timestamps are encrypted, so
        // filter and sort after decryption
        List<TransactionFacts> transactions = await TransactionFacts
            .Read(criteria.ApplyServerFilters(context.BankTransactions.InView(view), context, view))
            .ToListAsync(cancellationToken);

        // Money isn't converted, so another currency's can't be added in
        return (TransactionOrder.Newest(transactions
            .Where(static x => AppCurrency.IsApps(x.Currency, CultureInfo.CurrentCulture))
            .Where(x => includeTransfers || x.CountsAsIncomeOrSpending)
            .Where(x => criteria.MatchesClientFilters(x, customTags, view))), customTags);
    }
}
