using System.ComponentModel;
using FinanceTracker.Contracts.Bills;
using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.Dashboard;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Infrastructure.Common.Accounts;

namespace FinanceTracker.Ai.Tools.Bills;

/// <summary>
/// Tools for the user's bills and regular payments.
/// </summary>
/// <param name="billsService">Reads the bills, the same as the bills page.</param>
/// <param name="dashboardService">Reads the payments coming up, the same as the dashboard.</param>
/// <param name="accountReader">Reads the accounts.</param>
/// <param name="timeProvider">The clock, whose time zone the days are in.</param>
/// <param name="pageLinks">Makes the links to the pages its results can be checked on.</param>
public sealed class BillTools(IBillsService billsService, IDashboardService dashboardService,
    IAccountReader accountReader, TimeProvider timeProvider, PageLinks pageLinks)
{
    /// <summary>
    /// How many upcoming payments are returned when the model doesn't say.
    /// </summary>
    private const int DefaultCount = 10;

    /// <summary>
    /// Goes with a result without any payments.
    /// </summary>
    private const string NoBillsDue =
        "No bills FinTrack knows of are due then. Say that, rather than that the user has nothing to pay.";

    /// <summary>
    /// The bills due in a month.
    /// </summary>
    /// <param name="year">The year.</param>
    /// <param name="month">The month.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    [AiTool("get_bills")]
    [Description("Shows the user's bills, subscriptions and standing orders due in a month: what each was " +
        "expected to cost, what was paid, and which are late. For the bills themselves use list_bills.")]
    public async Task<BillMonth> GetBillsAsync(
        [Description("The year, such as 2026.")] int year,
        [Description("The month, 1 to 12.")] int month,
        CancellationToken cancellationToken = default)
    {
        Dictionary<Guid, string> accounts = await AccountNamesAsync(cancellationToken);
        BillMonthOverview overview = await billsService.GetMonthAsync(year, month, cancellationToken);
        List<BillDue> payments = [];

        foreach (BillStatus status in overview.Bills)
        {
            foreach (BillPeriod period in status.Periods)
            {
                payments.Add(new BillDue(status.Bill.Name, status.Bill.Payee, period.Due, period.Expected,
                    period.Paid, period.State)
                {
                    PaidOn = period.PaidOn,
                    Account = accounts.GetValueOrDefault(status.Bill.AccountId, status.Bill.AccountName),
                    SharedBy = status.Bill.SharedBy
                });
            }
        }

        List<BillDue> soonestFirst = payments
            .OrderBy(static x => x.Due)
            .Take(ToolText.MostRows)
            .ToList();

        return new BillMonth(overview.Start, overview.End, overview.Committed, overview.Due, overview.Paid,
            soonestFirst, payments.Count == 0 ? NoBillsDue : ToolText.FromBanks,
            pageLinks.For($"{ToolLinks.Bills}{MonthLink.Write(overview.Month.Year, overview.Month.Month)}"));
    }

    /// <summary>
    /// The user's bills.
    /// </summary>
    /// <param name="includeEnded">Whether those that have ended are given too.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    [AiTool("list_bills")]
    [Description("Lists the user's bills and subscriptions: who each is paid to, from which account, how often, what " +
        "it costs and when it was last paid. Also payments that look like a subscription but aren't confirmed.")]
    public async Task<BillList> ListBillsAsync(
        [Description("Whether to include bills that have ended. Defaults to false.")] bool includeEnded = false,
        CancellationToken cancellationToken = default)
    {
        Dictionary<Guid, string> accounts = await AccountNamesAsync(cancellationToken);
        List<BillFound> bills = [];

        await foreach (Bill bill in billsService.GetBillsAsync(cancellationToken))
        {
            if (bill.EndedOn is null || includeEnded)
            {
                bills.Add(new BillFound(bill.Name, bill.Payee,
                    accounts.GetValueOrDefault(bill.AccountId, bill.AccountName), bill.Source, bill.Frequency,
                    bill.ExpectedAmount, bill.MonthlyCost, bill.NextDue, bill.LastPaid, bill.LastPaidOn,
                    bill.StartsOn, bill.EndedOn, bill.SharedBy));
            }
        }

        List<BillSuggested> suggestions = [];

        await foreach (BillSuggestion suggestion in billsService.GetSuggestionsAsync(cancellationToken))
        {
            suggestions.Add(new BillSuggested(suggestion.Name,
                accounts.GetValueOrDefault(suggestion.AccountId, suggestion.AccountName), suggestion.Frequency,
                suggestion.Amount, suggestion.NextDue));
        }

        return new BillList(bills.Take(ToolText.MostRows).ToList(), bills.Count > ToolText.MostRows,
            bills.Sum(static x => x.MonthlyCost), suggestions.Take(ToolText.MostRows).ToList(),
            bills.Count == 0 ? ToolText.NoneKept("bills") : ToolText.FromBanks, pageLinks.For(ToolLinks.Bills));
    }

    /// <summary>
    /// The next bill payments, only those due within <paramref name="days"/> when it's given.
    /// </summary>
    /// <param name="days">How many days ahead, null for no limit.</param>
    /// <param name="count">How many at most.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    [AiTool("get_upcoming_payments")]
    [Description("Lists the user's next bill payments, soonest first, including any that are late. Use days for " +
                 "questions like the next 10 days.")]
    public async Task<UpcomingPayments> GetUpcomingPaymentsAsync(
        [Description("Only payments due within this many days from today, late ones included. Leave out for the " +
                     "next ones whenever they're due.")]
        int? days = null,
        [Description("How many at most, 1 to 50. Defaults to 10.")] int count = DefaultCount,
        CancellationToken cancellationToken = default)
    {
        int take = Math.Clamp(count, 1, ToolText.MostRows);
        DateOnly? lastDay = LastDay(days);
        List<UpcomingBill> payments = [];

        await foreach (UpcomingPayment payment in dashboardService.GetUpcomingPaymentsAsync(take, cancellationToken))
        {
            if (lastDay is { } last && payment.Due > last && payment.State != BillState.Late)
            {
                continue;
            }

            payments.Add(new UpcomingBill(payment.PaymentName, payment.PaymentType, payment.Due, payment.Amount,
                payment.State));
        }

        return new UpcomingPayments(payments, pageLinks.For(ToolLinks.Bills))
        {
            Note = payments.Count == 0 ? NoBillsDue : null
        };
    }

    /// <summary>
    /// The user's accounts in words, by id, with their bank.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<Dictionary<Guid, string>> AccountNamesAsync(CancellationToken cancellationToken) =>
        (await accountReader.GetAccountsAsync(cancellationToken)).ToDictionary(static x => x.Id, AccountLabel.For);

    /// <summary>
    /// The last day a payment can be due within <paramref name="days"/> from today, null for no limit.
    /// </summary>
    /// <param name="days">How many days ahead, null for no limit.</param>
    private DateOnly? LastDay(int? days)
    {
        if (days is not { } ahead)
        {
            return null;
        }

        DateOnly today = DateOnly.FromDateTime(timeProvider.GetLocalNow().DateTime);

        return today.AddDays(Math.Max(ahead, 0));
    }
}
