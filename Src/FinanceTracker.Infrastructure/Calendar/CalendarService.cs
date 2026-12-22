using System.Runtime.CompilerServices;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Calendar;
using FinanceTracker.Contracts.Debts;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.OpenBanking.Transfers;
using FinanceTracker.Domain.Renewals;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Bills;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Common.Persistence;
using FinanceTracker.Infrastructure.Renewals;
using FinanceTracker.Infrastructure.SavingsGoals;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using CalendarEvent = FinanceTracker.Contracts.Calendar.CalendarEvent;
using ContractSavingsGoal = FinanceTracker.Contracts.SavingsGoals.SavingsGoal;
using DomainCalendarEvent = FinanceTracker.Domain.Calendar.CalendarEvent;
using DomainSavingsGoal = FinanceTracker.Domain.SavingsGoals.SavingsGoal;

namespace FinanceTracker.Infrastructure.Calendar;

/// <inheritdoc cref="ICalendarService"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<ICalendarService>]
public class CalendarService : ServiceBase<CalendarService>, ICalendarService
{
    private readonly TimeProvider _timeProvider;
    private readonly ISavingsGoalsService _savingsGoalsService;
    private readonly IDebtsService _debtsService;
    private readonly IAccountScope _accountScope;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="savingsGoalsService">Gives the savings goals.</param>
    /// <param name="debtsService">Gives the debts.</param>
    /// <param name="accountScope">Which accounts the user can see and change.</param>
    public CalendarService(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<CalendarService> logger,
        TimeProvider timeProvider, ISavingsGoalsService savingsGoalsService, IDebtsService debtsService,
        IAccountScope accountScope)
        : base(currentUser, financeTrackerContextFactory, logger)
    {
        _accountScope = accountScope;
        _timeProvider = timeProvider;
        _savingsGoalsService = savingsGoalsService;
        _debtsService = debtsService;
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<CalendarItems> GetMonthItemsAsync(int month, int year,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        int daysInMonth = DateTime.DaysInMonth(year, month);
        DateTime startDate = new(year, month, 1, 0, 0, 0, DateTimeKind.Utc);
        DateTime endDate = startDate.AddMonths(1);

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // Transaction timestamps / goal dates are encrypted at rest, so the month's transactions are found by their day
        // blind index, then filtered exactly once decrypted.
        // The calendar is income and spending, so transfers are left out like the dashboard's totals
        AccountsInView view = await _accountScope.ResolveAsync(context, cancellationToken);

        List<CalendarTransactionItem> transactionItems = (await context.BankTransactions.InView(view)
                .WhereEncryptedDayBetween(x => x.OccurredAt, startDate, endDate, context)
                .Where(static x => x.Transfer == null || x.Transfer.Decision != TransferDecision.Transfer)
                .AsNoTracking()
                .ToListAsync(cancellationToken))
            .Select(x => new CalendarTransactionItem
            {
                Description = view.DescriptionOf(x),
                Amount = x.Amount,
                TransactionType = x.Type.ToString(),
                TransactionTime = x.OccurredAt,
                Currency = x.Currency
            })
            .ToList();

        List<IGrouping<DateTime, CalendarTransactionItem>> transactions = transactionItems
            .Where(x => x.TransactionTime >= startDate && x.TransactionTime < endDate)
            .GroupBy(static x => x.TransactionTime.Date)
            .ToList();

        // Their own goals and those shared with them, outside Just me
        List<CalendarGoalItem> goalItems = (await SharedGoals.ForAsync(context, UserId, view, cancellationToken))
            .Select(static x => new CalendarGoalItem { Name = x.Item.Name, GoalCompletionDate = x.Item.TargetDate })
            .ToList();

        List<IGrouping<DateTime, CalendarGoalItem>> goals = goalItems
            .Where(x => x.GoalCompletionDate is { } goalDate && goalDate >= startDate && goalDate < endDate)
            .GroupBy(static x => x.GoalCompletionDate!.Value.Date)
            .ToList();

        DateOnly first = DateOnly.FromDateTime(startDate);
        DateOnly last = DateOnly.FromDateTime(endDate).AddDays(-1);

        List<Bill> visibleBills = (await SharedBills.ForAsync(context, UserId, view, cancellationToken))
            .Select(static x => x.Item)
            .ToList();

        Dictionary<DateOnly, List<CalendarBillItem>> bills = await LoadBillsAsync(context, view, visibleBills, first,
            last, cancellationToken);

        Dictionary<DateOnly, List<CalendarBillEndItem>> billEnds = BillEnds(visibleBills, first, last);

        Dictionary<DateOnly, List<CalendarEventItem>> events = await LoadEventsAsync(context, view, first, last,
            cancellationToken);

        Dictionary<DateOnly, List<CalendarDebtItem>> debts = await LoadDebtsAsync(view, first, last,
            cancellationToken);

        Dictionary<DateOnly, List<CalendarPurchaseItem>> purchaseDates = await LoadPurchaseDatesAsync(context, view,
            first, last, cancellationToken);

        Dictionary<DateOnly, List<CalendarRenewalItem>> renewals = await LoadRenewalsAsync(context, view, first,
            last, cancellationToken);

        for (int i = 0; i < daysInMonth; i++)
        {
            DateTime date = startDate.AddDays(i);
            DateOnly day = DateOnly.FromDateTime(date);

            CalendarItems response = new()
            {
                Date = date,
                Transactions = transactions.Where(x => x.Key == date).SelectMany(static x => x),
                Goals = goals.Where(x => x.Key == date).SelectMany(static x => x),
                Bills = bills.GetValueOrDefault(day, []),
                Events = events.GetValueOrDefault(day, []),
                Debts = debts.GetValueOrDefault(day, []),
                BillEnds = billEnds.GetValueOrDefault(day, []),
                PurchaseDates = purchaseDates.GetValueOrDefault(day, []),
                Renewals = renewals.GetValueOrDefault(day, [])
            };

            yield return response;
        }
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<CalendarEvent> GetEventsAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // Their own and those shared with them
        List<VisibleItem<DomainCalendarEvent>> calendarEvents = await VisibleEventsAsync(context, justMe: false,
            cancellationToken);

        Dictionary<Guid, string> goalNames = await LoadGoalNamesAsync(context,
            calendarEvents.Select(static x => x.Item).ToList(), cancellationToken);

        DateOnly today = _timeProvider.Today;

        // Dates and titles are encrypted, so they're ordered once decrypted
        IEnumerable<CalendarEvent> ordered = calendarEvents
            .Select(x => CalendarEventMapper.ToContract(x.Item, GoalName(x.Item, goalNames), today, x.SharedBy,
                x.CanChange))
            .OrderBy(static x => x.NextOn is null)
            .ThenBy(static x => x.NextOn)
            .ThenBy(static x => x.Title, StringComparer.CurrentCultureIgnoreCase);

        foreach (CalendarEvent calendarEvent in ordered)
        {
            yield return calendarEvent;
        }
    }

    /// <inheritdoc/>
    public async Task<CalendarEvent> AddEventAsync(SaveCalendarEvent calendarEvent,
        CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        DomainCalendarEvent added = new(UserId, calendarEvent.Title, calendarEvent.Date,
            CalendarEventMapper.ToDomain(calendarEvent.Recurrence));

        DomainSavingsGoal? goal = await ApplyAsync(context, added, calendarEvent, cancellationToken);

        context.CalendarEvents.Add(added);

        await NameCheck.SaveKeepingNamesApartAsync(context, NameTakenException.SavingsGoal, calendarEvent.Title,
            cancellationToken);

        Logger.LogChanged(UserId, "created", "calendar event", added.Id);

        return CalendarEventMapper.ToContract(added, goal?.Name, _timeProvider.Today);
    }

    /// <inheritdoc/>
    public async Task<CalendarEvent> UpdateEventAsync(Guid id, SaveCalendarEvent calendarEvent,
        CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // Their own, or one shared with them with changes allowed, whose savings stay its owner's to set
        VisibleItem<DomainCalendarEvent> visible = await VisibleEventAsync(context, id, mustChange: true,
            cancellationToken);

        DomainCalendarEvent updated = await context.CalendarEvents.SingleAsync(x => x.Id == id, cancellationToken);
        context.RecordSharedChange(UserId, updated, SharedThing.CalendarEvent, SharedChange.Changed);

        updated.Rename(calendarEvent.Title);
        updated.Reschedule(calendarEvent.Date, CalendarEventMapper.ToDomain(calendarEvent.Recurrence));

        // After rescheduling, which stops a one-off event moving its goal on, so that isn't counted as a change
        updated.EnsureSavingsAreUnchangedFor(UserId, calendarEvent.SavingsTarget, calendarEvent.SavingsGoalId,
            calendarEvent.CreateSavingsGoal, calendarEvent.RollsGoalOn);

        string? goalName;

        if (visible.IsOwn)
        {
            DomainSavingsGoal? goal = await ApplyAsync(context, updated, calendarEvent, cancellationToken);
            goalName = goal?.Name;
        }
        else
        {
            updated.ChangeNotes(calendarEvent.Notes);
            goalName = GoalName(updated, await LoadGoalNamesAsync(context, [updated], cancellationToken));
        }

        await NameCheck.SaveKeepingNamesApartAsync(context, NameTakenException.SavingsGoal, calendarEvent.Title,
            cancellationToken);

        Logger.LogChanged(UserId, "updated", "calendar event", id);

        return CalendarEventMapper.ToContract(updated, goalName, _timeProvider.Today, visible.SharedBy,
            visible.CanChange);
    }

    /// <inheritdoc/>
    public async Task DeleteEventAsync(Guid id, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        DomainCalendarEvent calendarEvent = await FindEventAsync(context, id, cancellationToken);

        context.CalendarEvents.Remove(calendarEvent);
        await context.SaveChangesAsync(cancellationToken);
        Logger.LogChanged(UserId, "deleted", "calendar event", id);
    }

    /// <summary>
    /// The user's event.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="id">The event.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<DomainCalendarEvent> FindEventAsync(FinanceTrackerContext context, Guid id,
        CancellationToken cancellationToken)
    {
        return await context.CalendarEvents.OwnedBy(UserId)
            .SingleOrNotFoundAsync(x => x.Id == id, "event", cancellationToken);
    }

    /// <summary>
    /// Everything but its title and date onto <paramref name="target"/>, creating or finding the goal it saves in.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="target">The event to change.</param>
    /// <param name="calendarEvent">The event.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Its goal, null without one.</returns>
    private async Task<DomainSavingsGoal?> ApplyAsync(FinanceTrackerContext context, DomainCalendarEvent target,
        SaveCalendarEvent calendarEvent, CancellationToken cancellationToken)
    {
        target.ChangeNotes(calendarEvent.Notes);
        target.SetSavingsTarget(calendarEvent.SavingsTarget);

        DomainSavingsGoal? goal = await GoalForAsync(context, target, calendarEvent, cancellationToken);

        if (goal is null)
        {
            target.UnlinkSavingsGoal();

            return null;
        }

        target.LinkSavingsGoal(goal);
        target.SetRollsGoalOn(calendarEvent.RollsGoalOn);

        return goal;
    }

    /// <summary>
    /// A new goal named after the event and aimed at its target by its next date, the user's chosen goal, or none.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="target">The event to change.</param>
    /// <param name="calendarEvent">The event.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="InvalidOperationException">The chosen goal isn't the user's.</exception>
    /// <exception cref="NameTakenException">A new goal's name, the event's title, is already a goal's.</exception>
    private async Task<DomainSavingsGoal?> GoalForAsync(FinanceTrackerContext context, DomainCalendarEvent target,
        SaveCalendarEvent calendarEvent, CancellationToken cancellationToken)
    {
        if (calendarEvent.CreateSavingsGoal)
        {
            await SavingsGoalNames.EnsureFreeAsync(context, UserId, target.Title, null, cancellationToken);
            DateOnly targetDate = target.NextOn(_timeProvider.Today) ?? target.Date;

            DomainSavingsGoal created = new(UserId, target.Title, 0, 0, calendarEvent.SavingsTarget ?? 0,
                targetDate.ToDateTime(TimeOnly.MinValue));

            context.SavingsGoals.Add(created);

            return created;
        }

        if (calendarEvent.SavingsGoalId is not { } goalId)
        {
            return null;
        }

        return await context.SavingsGoals.OwnedBy(UserId)
            .SingleOrNotFoundAsync(x => x.Id == goalId, "savings goal", cancellationToken);
    }

    /// <summary>
    /// The user's events on each day from <paramref name="first"/> to <paramref name="last"/>, yearly ones each year,
    /// with what's saved in their goals.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="view">The accounts the user sees.</param>
    /// <param name="first">The first day.</param>
    /// <param name="last">The last day.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<Dictionary<DateOnly, List<CalendarEventItem>>> LoadEventsAsync(FinanceTrackerContext context,
        AccountsInView view, DateOnly first, DateOnly last, CancellationToken cancellationToken)
    {
        // Their own and, outside Just me, those shared with them. Dates are encrypted, so each event is checked once
        // decrypted
        List<VisibleItem<DomainCalendarEvent>> calendarEvents = await VisibleEventsAsync(context, view.IsJustMe,
            cancellationToken);

        Dictionary<DateOnly, List<CalendarEventItem>> byDay = [];

        if (calendarEvents.Count == 0)
        {
            return byDay;
        }

        Dictionary<Guid, ContractSavingsGoal> goals = await LoadGoalsAsync(
            calendarEvents.Select(static x => x.Item).ToList(), cancellationToken);

        for (DateOnly day = first; day <= last; day = day.AddDays(1))
        {
            foreach ((DomainCalendarEvent calendarEvent, string? sharedBy, _) in calendarEvents
                         .Where(x => x.Item.OccursOn(day)))
            {
                ContractSavingsGoal? goal = null;

                if (calendarEvent.SavingsGoalId is { } goalId)
                {
                    goal = goals.GetValueOrDefault(goalId);
                }

                AddTo(byDay, day, CalendarEventMapper.ToItem(calendarEvent, goal?.Name, goal?.Saved, sharedBy));
            }
        }

        return byDay;
    }

    /// <summary>
    /// The user's goals with what each has saved, when any event saves in one.
    /// </summary>
    /// <param name="calendarEvents">The events.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<Dictionary<Guid, ContractSavingsGoal>> LoadGoalsAsync(
        List<DomainCalendarEvent> calendarEvents, CancellationToken cancellationToken)
    {
        if (calendarEvents.All(static x => x.SavingsGoalId is null))
        {
            return [];
        }

        List<ContractSavingsGoal> goals = await _savingsGoalsService.GetSavingsGoalsAsync(cancellationToken)
            .ToListAsync(cancellationToken);

        return goals.ToDictionary(static x => x.Id);
    }

    /// <summary>
    /// The names of the goals <paramref name="calendarEvents"/> save in, whoever's, as a shared event's goal is its
    /// owner's.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="calendarEvents">The events.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<Dictionary<Guid, string>> LoadGoalNamesAsync(FinanceTrackerContext context,
        List<DomainCalendarEvent> calendarEvents, CancellationToken cancellationToken)
    {
        List<Guid> goalIds = calendarEvents.Select(static x => x.SavingsGoalId).OfType<Guid>().ToList();

        return await context.SavingsGoals.AsNoTracking()
            .Where(x => goalIds.Contains(x.Id))
            .ToDictionaryAsync(static x => x.Id, static x => x.Name, cancellationToken);
    }

    /// <summary>
    /// The user's events and, unless <paramref name="justMe"/>, those shared with them.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="justMe">Whether the user's view is Just me.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private Task<List<VisibleItem<DomainCalendarEvent>>> VisibleEventsAsync(FinanceTrackerContext context,
        bool justMe, CancellationToken cancellationToken) =>
        SharedChosenItems.ForAsync(context, context.CalendarEvents, UserId, ShareItemType.CalendarEvent, justMe,
            cancellationToken);

    /// <summary>
    /// Event <paramref name="id"/>, the user's own or one shared with them.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="id">Its id.</param>
    /// <param name="mustChange">Whether they must be allowed to change it.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="InvalidOperationException">They can't see it, or can't change it.</exception>
    private async Task<VisibleItem<DomainCalendarEvent>> VisibleEventAsync(FinanceTrackerContext context, Guid id,
        bool mustChange, CancellationToken cancellationToken)
    {
        VisibleItem<DomainCalendarEvent>? found = (await VisibleEventsAsync(context, justMe: false,
                cancellationToken))
            .SingleOrDefault(x => x.Item.Id == id);

        if (found is null || (mustChange && !found.CanChange))
        {
            throw new NotFoundException($"No event {id} the user can see or change was found.");
        }

        return found;
    }

    /// <summary>
    /// The name of the goal an event saves in, null without one.
    /// </summary>
    /// <param name="calendarEvent">The event.</param>
    /// <param name="goalNames">The goals' names, by id.</param>
    private static string? GoalName(DomainCalendarEvent calendarEvent, Dictionary<Guid, string> goalNames)
    {
        if (calendarEvent.SavingsGoalId is not { } goalId)
        {
            return null;
        }

        return goalNames.GetValueOrDefault(goalId);
    }

    /// <summary>
    /// Whether <paramref name="debt"/> belongs in <paramref name="view"/>. It does when it's their own, shared
    /// outside Just me, or follows an account still in it, such as a joint account's.
    /// </summary>
    /// <param name="debt">The debt.</param>
    /// <param name="view">The accounts the user sees.</param>
    private static bool InView(Debt debt, AccountsInView view)
    {
        if (debt.SharedBy is null || !view.IsJustMe)
        {
            return true;
        }

        return debt.AccountId is { } accountId && view.Contains(accountId);
    }

    /// <summary>
    /// Each debt still owing's forecast pay-off day, its goal, and when a mortgage's deal ends, from
    /// <paramref name="first"/> to <paramref name="last"/>. Their own and those shared with them, though Just me
    /// leaves out those shared, as <paramref name="view"/> does their accounts.
    /// </summary>
    /// <param name="view">The accounts the user sees.</param>
    /// <param name="first">The first day.</param>
    /// <param name="last">The last day.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<Dictionary<DateOnly, List<CalendarDebtItem>>> LoadDebtsAsync(AccountsInView view,
        DateOnly first, DateOnly last, CancellationToken cancellationToken)
    {
        Dictionary<DateOnly, List<CalendarDebtItem>> byDay = [];

        await foreach (Debt debt in _debtsService.GetDebtsAsync(cancellationToken))
        {
            if (debt.Owed <= 0 || !InView(debt, view))
            {
                continue;
            }

            if (debt.Forecast.PaidOffOn is { } paidOffOn && paidOffOn >= first && paidOffOn <= last)
            {
                AddTo(byDay, paidOffOn,
                    new CalendarDebtItem { DebtId = debt.Id, Name = debt.Name, Kind = CalendarDebtDate.PaidOff });
            }

            if (debt.PayOffGoal is { } goal && goal >= first && goal <= last)
            {
                AddTo(byDay, goal, new CalendarDebtItem
                {
                    DebtId = debt.Id, Name = debt.Name, Kind = CalendarDebtDate.Goal, OnTrack = debt.OnTrack
                });
            }

            if (debt is { IsMortgage: true, DealEndsOn: { } dealEnds } && dealEnds >= first && dealEnds <= last)
            {
                AddTo(byDay, dealEnds,
                    new CalendarDebtItem { DebtId = debt.Id, Name = debt.Name, Kind = CalendarDebtDate.DealEnds });
            }
        }

        return byDay;
    }

    /// <summary>
    /// The renewals the user sees due from <paramref name="first"/> to <paramref name="last"/>, by day.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="view">The accounts the user sees, saying whether they chose Just me.</param>
    /// <param name="first">The first day.</param>
    /// <param name="last">The last day.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<Dictionary<DateOnly, List<CalendarRenewalItem>>> LoadRenewalsAsync(
        FinanceTrackerContext context, AccountsInView view, DateOnly first, DateOnly last,
        CancellationToken cancellationToken)
    {
        // Their own and, outside Just me, those shared with them. Dates are encrypted, so each is checked decrypted
        List<VisibleItem<Renewal>> renewals = await SharedRenewals.ForAsync(context, UserId, view.IsJustMe,
            cancellationToken);

        Dictionary<DateOnly, List<CalendarRenewalItem>> byDay = [];

        foreach (Renewal renewal in renewals.Select(static x => x.Item))
        {
            if (renewal.RenewsOn >= first && renewal.RenewsOn <= last)
            {
                AddTo(byDay, renewal.RenewsOn, new CalendarRenewalItem
                {
                    RenewalId = renewal.Id, Name = renewal.Name, Kind = RenewalMapper.ToContract(renewal.Kind)
                });
            }
        }

        return byDay;
    }

    /// <summary>
    /// The last days to return things bought, and their warranties' ends, from <paramref name="first"/> to
    /// <paramref name="last"/>, on the transactions in <paramref name="view"/>.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="view">The accounts the user sees.</param>
    /// <param name="first">The first day.</param>
    /// <param name="last">The last day.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<Dictionary<DateOnly, List<CalendarPurchaseItem>>> LoadPurchaseDatesAsync(
        FinanceTrackerContext context, AccountsInView view, DateOnly first, DateOnly last,
        CancellationToken cancellationToken)
    {
        // The dates are encrypted, but a purchase without one has nulls, so only those with dates are read
        List<BankTransaction> purchases = await context.BankTransactions.InView(view)
            .Where(static x => x.ReturnBy != null || x.WarrantyUntil != null)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        Dictionary<DateOnly, List<CalendarPurchaseItem>> byDay = [];

        foreach (BankTransaction purchase in purchases)
        {
            if (purchase.ReturnBy is { } returnBy && returnBy >= first && returnBy <= last)
            {
                AddTo(byDay, returnBy, ToItem(purchase, view, CalendarPurchaseDate.ReturnBy));
            }

            if (purchase.WarrantyUntil is { } warrantyUntil && warrantyUntil >= first && warrantyUntil <= last)
            {
                AddTo(byDay, warrantyUntil, ToItem(purchase, view, CalendarPurchaseDate.WarrantyEnds));
            }
        }

        return byDay;
    }

    /// <summary>
    /// A purchase's date as the calendar shows it.
    /// </summary>
    /// <param name="purchase">The transaction it was bought with.</param>
    /// <param name="view">The accounts the user sees, which decide the description they see.</param>
    /// <param name="kind">Which of its dates it is.</param>
    private CalendarPurchaseItem ToItem(BankTransaction purchase, AccountsInView view, CalendarPurchaseDate kind) =>
        new()
        {
            TransactionId = purchase.Id,
            Description = view.DescriptionOf(purchase),
            Paid = -purchase.Amount,
            BoughtOn = purchase.OccurredAt.LocalDayIn(_timeProvider.LocalTimeZone),
            Kind = kind
        };

    /// <summary>
    /// Adds an item to a day's list, starting it when it's the first.
    /// </summary>
    /// <typeparam name="T">The item's type.</typeparam>
    /// <param name="byDay">The items by day.</param>
    /// <param name="day">The day.</param>
    /// <param name="item">The item.</param>
    private static void AddTo<T>(Dictionary<DateOnly, List<T>> byDay, DateOnly day, T item)
    {
        if (!byDay.TryGetValue(day, out List<T>? items))
        {
            items = [];
            byDay.Add(day, items);
        }

        items.Add(item);
    }

    /// <summary>
    /// Each bill's periods due from <paramref name="first"/> to <paramref name="last"/>, by the day they're due.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="view">The accounts the user sees, whose transactions pay the bills.</param>
    /// <param name="bills">Their own bills and those shared with them through <paramref name="view"/>, so Just me
    /// leaves out the shared ones.</param>
    /// <param name="first">The first day.</param>
    /// <param name="last">The last day.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<Dictionary<DateOnly, List<CalendarBillItem>>> LoadBillsAsync(FinanceTrackerContext context,
        AccountsInView view, List<Bill> bills, DateOnly first, DateOnly last, CancellationToken cancellationToken)
    {
        List<Guid> billIds = bills.Select(static x => x.Id).ToList();

        List<BankTransaction> payments = await context.BankTransactions.InView(view).AsNoTracking()
            .Where(x => x.BillPayment != null && x.BillPayment.BillId != null &&
                        billIds.Contains(x.BillPayment.BillId.Value))
            .ToListAsync(cancellationToken);

        DateOnly today = _timeProvider.Today;
        Dictionary<DateOnly, List<CalendarBillItem>> byDay = [];

        foreach (Bill bill in bills)
        {
            foreach (BillPeriod period in BillCalculator.Periods(bill, payments, first, last,
                         _timeProvider.LocalTimeZone, today))
            {
                AddTo(byDay, period.Due, ToItem(bill, period));
            }
        }

        return byDay;
    }

    /// <summary>
    /// The days from <paramref name="first"/> to <paramref name="last"/> a running bill's free trial or contract ends.
    /// </summary>
    /// <param name="bills">The bills the user sees.</param>
    /// <param name="first">The first day.</param>
    /// <param name="last">The last day.</param>
    private static Dictionary<DateOnly, List<CalendarBillEndItem>> BillEnds(List<Bill> bills, DateOnly first,
        DateOnly last)
    {
        Dictionary<DateOnly, List<CalendarBillEndItem>> byDay = [];

        foreach (Bill bill in bills.Where(static x => !x.HasEnded))
        {
            if (bill.TrialEndsOn is { } trialEnds && trialEnds >= first && trialEnds <= last)
            {
                AddTo(byDay, trialEnds,
                    new CalendarBillEndItem { BillId = bill.Id, Name = bill.Name, Kind = CalendarBillEnd.TrialEnds });
            }

            if (bill.ContractEndsOn is { } contractEnds && contractEnds >= first && contractEnds <= last)
            {
                AddTo(byDay, contractEnds,
                    new CalendarBillEndItem
                    {
                        BillId = bill.Id, Name = bill.Name, Kind = CalendarBillEnd.ContractEnds
                    });
            }
        }

        return byDay;
    }

    /// <summary>
    /// A bill period as the calendar shows it, what was paid once it's paid.
    /// </summary>
    /// <param name="bill">The bill.</param>
    /// <param name="period">The period.</param>
    private static CalendarBillItem ToItem(Bill bill, BillPeriod period)
    {
        decimal amount = period.Expected;

        if (period.PaymentIds.Count > 0)
        {
            amount = period.Paid;
        }

        return new CalendarBillItem
        {
            BillId = bill.Id,
            Name = bill.Name,
            Amount = amount,
            State = Enum.Parse<Contracts.Bills.BillState>(period.State.ToString())
        };
    }
}
