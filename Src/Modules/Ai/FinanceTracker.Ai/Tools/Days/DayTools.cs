using System.ComponentModel;
using FinanceTracker.Ai.Tools.Transactions;
using FinanceTracker.Contracts.Calendar;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Infrastructure.Common.Accounts;

namespace FinanceTracker.Ai.Tools.Days;

/// <summary>
/// Tools for what happened, or is due, on a day.
/// </summary>
/// <param name="calendarService">Reads what's due, the same as the calendar page.</param>
/// <param name="transactionsService">Reads the transactions, the same as the transactions page.</param>
/// <param name="accountReader">Reads the accounts.</param>
/// <param name="timeProvider">The clock, whose time zone the days are in.</param>
/// <param name="pageLinks">Makes the links to the pages its results can be checked on.</param>
public sealed class DayTools(ICalendarService calendarService, ITransactionsService transactionsService,
    IAccountReader accountReader, TimeProvider timeProvider, PageLinks pageLinks)
{
    /// <summary>
    /// How many days can be asked for at once.
    /// </summary>
    private const int MostDays = 31;

    /// <summary>
    /// Goes with what there is.
    /// </summary>
    private const string HowToRead =
        "A bill that's paid is there once as a Bill and again as its Transaction, so never add the two. " +
        ToolText.FromBanks + " " + ToolText.FromPeople;

    /// <summary>
    /// Goes with nothing.
    /// </summary>
    private const string Nothing =
        "FinTrack has nothing on those days. Say that, rather than that nothing happened.";

    /// <summary>
    /// What happened, or is due, from one day to another.
    /// </summary>
    /// <param name="from">The first day.</param>
    /// <param name="to">The last day.</param>
    /// <param name="kinds">Only these kinds.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>What there is, or a <see cref="ToolRefusal"/> for too many days.</returns>
    [AiTool("get_days")]
    [Description("Shows everything on a day, or up to 31 days: transactions, bills due, calendar events, savings " +
        "goal dates and debt dates. Use it for questions like what happened on a day or what's on this week.")]
    public async Task<object> GetDaysAsync(
        [Description("The first day, as yyyy-MM-dd.")] DateOnly from,
        [Description("The last day, as yyyy-MM-dd. Leave out for just the first.")] DateOnly? to = null,
        [Description("Only these kinds, any of Transaction, Bill, Event, SavingsGoal and Debt. Leave out for all.")]
        List<DayItemKind>? kinds = null,
        CancellationToken cancellationToken = default)
    {
        DateOnly last = to ?? from;

        if (from > last)
        {
            return ToolText.DatesBackwards();
        }

        if (last.DayNumber - from.DayNumber >= MostDays)
        {
            return new ToolRefusal($"That's more than {MostDays} days, so nothing was looked up. Call again with " +
                                   "fewer, or use get_totals or search_transactions for longer.");
        }

        List<DayItem> items = [];

        if (IsAsked(kinds, DayItemKind.Transaction))
        {
            items.AddRange(await TransactionsAsync(from, last, cancellationToken));
        }

        if (kinds is not { Count: > 0 } || kinds.Exists(static x => x != DayItemKind.Transaction))
        {
            List<DayItem> planned = await PlannedAsync(from, last, cancellationToken);
            items.AddRange(planned.FindAll(x => IsAsked(kinds, x.Kind)));
        }

        // What's planned first each day, so a day's transactions never push it past the most shown
        List<DayItem> inOrder = items
            .OrderBy(static x => x.Date)
            .ThenBy(static x => x.Kind == DayItemKind.Transaction)
            .ToList();

        return new DayList(inOrder.Take(ToolText.MostRows).ToList(), inOrder.Count > ToolText.MostRows,
            inOrder.Count == 0 ? Nothing : HowToRead, pageLinks.For(ToolLinks.Calendar))
        {
            Period = ToolText.Period(from, last)
        };
    }

    /// <summary>
    /// Whether a kind was asked for.
    /// </summary>
    /// <param name="kinds">The kinds asked for, null or empty for all.</param>
    /// <param name="kind">The kind.</param>
    private static bool IsAsked(List<DayItemKind>? kinds, DayItemKind kind) =>
        kinds is not { Count: > 0 } || kinds.Contains(kind);

    /// <summary>
    /// The transactions from one day to another. Not the calendar's own, which leave transfers out and split days at
    /// midnight UTC.
    /// </summary>
    /// <param name="from">The first day.</param>
    /// <param name="to">The last day.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<DayItem>> TransactionsAsync(DateOnly from, DateOnly to,
        CancellationToken cancellationToken)
    {
        TransactionReader reader = new(timeProvider, (await accountReader.GetAccountsAsync(cancellationToken))
            .ToDictionary(static x => x.Id));

        List<DayItem> items = [];

        await foreach (Transaction transaction in transactionsService
            .GetAllTransactionsAsync(ToolFilters.For(timeProvider, from, to), cancellationToken))
        {
            TransactionFound found = reader.Read(transaction);

            items.Add(new DayItem(found.Date, DayItemKind.Transaction, found.Description, found.Amount,
                DetailsOf(found))
            {
                Account = found.Bank is null ? found.Account : $"{found.Account} ({found.Bank})",
                SharedBy = found.SharedBy
            });
        }

        return items;
    }

    /// <summary>
    /// More about a transaction, null for nothing.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    private static string? DetailsOf(TransactionFound transaction)
    {
        List<string> details = [];

        if (transaction.IsTransfer)
        {
            details.Add("Transfer, not income or spending");
        }

        if (transaction.Pending)
        {
            details.Add("Pending");
        }

        if (transaction.Tags.Count > 0)
        {
            details.Add($"Tagged {string.Join(", ", transaction.Tags)}");
        }

        return details.Count == 0 ? null : string.Join(". ", details);
    }

    /// <summary>
    /// The bills, events, goals and debts from one day to another.
    /// </summary>
    /// <param name="from">The first day.</param>
    /// <param name="to">The last day.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<DayItem>> PlannedAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        List<DayItem> items = [];
        DateOnly month = new(from.Year, from.Month, 1);

        while (month <= to)
        {
            await foreach (CalendarItems day in calendarService.GetMonthItemsAsync(month.Month, month.Year,
                cancellationToken))
            {
                DateOnly date = DateOnly.FromDateTime(day.Date);

                if (date >= from && date <= to)
                {
                    items.AddRange(PlannedOn(date, day));
                }
            }

            month = month.AddMonths(1);
        }

        return items;
    }

    /// <summary>
    /// The bills, events, goals and debts on a day.
    /// </summary>
    /// <param name="date">The day.</param>
    /// <param name="day">What's on it.</param>
    private static IEnumerable<DayItem> PlannedOn(DateOnly date, CalendarItems day)
    {
        foreach (CalendarBillItem bill in day.Bills)
        {
            yield return new DayItem(date, DayItemKind.Bill, bill.Name, bill.Amount, bill.State.ToString());
        }

        foreach (CalendarEventItem calendarEvent in day.Events)
        {
            yield return new DayItem(date, DayItemKind.Event, calendarEvent.Title, calendarEvent.SavingsTarget,
                calendarEvent.Notes)
            {
                SharedBy = calendarEvent.SharedBy
            };
        }

        foreach (CalendarGoalItem goal in day.Goals)
        {
            yield return new DayItem(date, DayItemKind.SavingsGoal, goal.Name, null, "Wanted by this day");
        }

        foreach (CalendarDebtItem debt in day.Debts)
        {
            yield return new DayItem(date, DayItemKind.Debt, debt.Name, null, DebtDetails(debt));
        }
    }

    /// <summary>
    /// What a debt's date on the calendar is.
    /// </summary>
    /// <param name="debt">The debt's date.</param>
    private static string DebtDetails(CalendarDebtItem debt)
    {
        if (debt.Kind == CalendarDebtDate.Goal)
        {
            return "Wanted paid off by this day";
        }

        if (debt.Kind == CalendarDebtDate.DealEnds)
        {
            return "Mortgage deal ends, a new deal can usually be chosen before then";
        }

        return "Forecast to be paid off";
    }
}
