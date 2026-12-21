using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Domain.Notifications;
using FinanceTracker.Domain.PayPeriods;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.PayPeriods;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.Notifications;

/// <summary>
/// Tells the current user when a budget's spending this month is on pace to go over, when it reaches the percentage
/// they're warned at, and when it goes over. A one-off budget's are for its whole total while it's running.
/// </summary>
/// <remarks>
/// Works from the Budgets page's own figures for the current month, so what's said matches what's shown. Keyed by
/// the budget and the month, so each is said once a month, or by the budget alone for a one-off, so once.
/// </remarks>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<ISyncNotices>]
public sealed class BudgetNotices : ServiceBase<BudgetNotices>, ISyncNotices
{
    /// <summary>
    /// Where budgets are dealt with.
    /// </summary>
    public const string BudgetsLink = "Budgets";

    private readonly TimeProvider _timeProvider;
    private readonly IBudgetsService _budgetsService;
    private readonly INotifier _notifier;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="budgetsService">Gives the budgets.</param>
    /// <param name="notifier">Raises notifications.</param>
    public BudgetNotices(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<BudgetNotices> logger,
        TimeProvider timeProvider, IBudgetsService budgetsService, INotifier notifier)
        : base(currentUser, financeTrackerContextFactory, logger)
    {
        _timeProvider = timeProvider;
        _budgetsService = budgetsService;
        _notifier = notifier;
    }

    /// <inheritdoc/>
    public async Task NotifyAsync(CancellationToken cancellationToken)
    {
        BudgetMonth month;
        int warningPercent;

        await using (FinanceTrackerContext context =
                     await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken))
        {
            month = await CurrentMonthAsync(context, cancellationToken);
            warningPercent = await WarningPercentAsync(context, cancellationToken);
        }

        BudgetMonthOverview overview = await _budgetsService.GetMonthAsync(month.Year, month.Month, cancellationToken);

        foreach (BudgetStatus budget in overview.Budgets)
        {
            await NotifyForAsync(budget, month, warningPercent, cancellationToken);
        }

        List<OneOffBudgetStatus> oneOffs = await _budgetsService.GetOneOffStatusesAsync(cancellationToken);

        foreach (OneOffBudgetStatus oneOff in oneOffs.Where(static x => x.State == OneOffBudgetState.Running))
        {
            await NotifyForAsync(oneOff, warningPercent, cancellationToken);
        }
    }

    /// <summary>
    /// Says it's over when it is, otherwise that it's near once it reaches <paramref name="warningPercent"/> of what
    /// it has, otherwise that it's on pace to go over. A budget with nothing to spend is only ever over.
    /// </summary>
    /// <param name="budget">How the budget is doing.</param>
    /// <param name="month">The month.</param>
    /// <param name="warningPercent">How much of the budget is spent before warning, as a percentage.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task NotifyForAsync(BudgetStatus budget, BudgetMonth month, int warningPercent,
        CancellationToken cancellationToken)
    {
        string spent = $"{NoticeText.Money(budget.Spent)} of {NoticeText.Money(budget.Available)} spent this month.";
        string name = NoticeText.Named(budget.Name, budget.SharedBy);

        if (budget.Spent > budget.Available)
        {
            await _notifier.NotifyWithAmountsAsync(NotificationKind.BudgetOverLimit, Key("budget-over", budget, month),
                $"{name} is {NoticeText.Money(budget.Spent - budget.Available)} over", $"{name} is over budget",
                spent, BudgetsLink, cancellationToken);

            return;
        }

        if (budget.Available > 0 && budget.Spent >= budget.Available * warningPercent / 100)
        {
            await _notifier.NotifyWithAmountsAsync(NotificationKind.BudgetNearLimit, Key("budget-near", budget, month),
                $"{name} has {NoticeText.Money(budget.Remaining)} left", $"{name} is nearly used up", spent,
                BudgetsLink, cancellationToken);

            return;
        }

        if (budget.GoingOver)
        {
            string over = NoticeText.Money(budget.OnPaceFor - budget.Available);

            await _notifier.NotifyWithAmountsAsync(NotificationKind.BudgetGoingOver, Key("budget-pace", budget, month),
                $"{name} is on pace for {NoticeText.Money(budget.OnPaceFor)}", $"{name} is on pace to go over",
                $"{spent} At this pace it'll be {over} over by the end of the month.", BudgetsLink,
                cancellationToken);
        }
    }

    /// <summary>
    /// The same for a running one-off budget, against its whole total.
    /// </summary>
    /// <param name="oneOff">How the budget is doing.</param>
    /// <param name="warningPercent">How much of the budget is spent before warning, as a percentage.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task NotifyForAsync(OneOffBudgetStatus oneOff, int warningPercent,
        CancellationToken cancellationToken)
    {
        string spent = $"{NoticeText.Money(oneOff.Spent)} of {NoticeText.Money(oneOff.Total)} spent.";
        string name = NoticeText.Named(oneOff.Name, oneOff.SharedBy);

        if (oneOff.Remaining < 0)
        {
            await _notifier.NotifyWithAmountsAsync(NotificationKind.BudgetOverLimit, Key("budget-over", oneOff),
                $"{name} is {NoticeText.Money(-oneOff.Remaining)} over", $"{name} is over budget", spent, BudgetsLink,
                cancellationToken);

            return;
        }

        if (oneOff.Total > 0 && oneOff.Spent >= oneOff.Total * warningPercent / 100)
        {
            await _notifier.NotifyWithAmountsAsync(NotificationKind.BudgetNearLimit, Key("budget-near", oneOff),
                $"{name} has {NoticeText.Money(oneOff.Remaining)} left", $"{name} is nearly used up", spent,
                BudgetsLink, cancellationToken);

            return;
        }

        if (oneOff.GoingOver)
        {
            string over = NoticeText.Money(oneOff.OnPaceFor - oneOff.Total);

            await _notifier.NotifyWithAmountsAsync(NotificationKind.BudgetGoingOver, Key("budget-pace", oneOff),
                $"{name} is on pace for {NoticeText.Money(oneOff.OnPaceFor)}", $"{name} is on pace to go over",
                $"{spent} At this pace it'll be {over} over by its last day.", BudgetsLink, cancellationToken);
        }
    }

    /// <summary>
    /// Keyed by a one-off budget alone, so each is said once.
    /// </summary>
    /// <param name="what">What the notification is about.</param>
    /// <param name="oneOff">The budget.</param>
    private static string Key(string what, OneOffBudgetStatus oneOff) => $"{what}:{oneOff.BudgetId:N}";

    /// <summary>
    /// Keyed by the budget and the month, so each is said once a month.
    /// </summary>
    /// <param name="what">What the notification is about.</param>
    /// <param name="budget">The budget.</param>
    /// <param name="month">The month.</param>
    private static string Key(string what, BudgetStatus budget, BudgetMonth month) =>
        $"{what}:{budget.BudgetId:N}:{month.Year:D4}{month.Month:D2}";

    /// <summary>
    /// The month the user's current period is named after, from pay to pay or a calendar month.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<BudgetMonth> CurrentMonthAsync(FinanceTrackerContext context,
        CancellationToken cancellationToken)
    {
        DateOnly today = _timeProvider.Today;
        PayCalendar calendar = await PayCalendars.ForUserAsync(context, UserId, today, cancellationToken);

        return BudgetCalculator.MonthOf(today, calendar);
    }

    /// <summary>
    /// How much of a budget is spent before warning, the default when the user has never changed it.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<int> WarningPercentAsync(FinanceTrackerContext context, CancellationToken cancellationToken)
    {
        NotificationSettings? settings = await context.NotificationSettings.OwnedBy(UserId).AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);

        return settings?.BudgetWarningPercent ?? NotificationSettings.DefaultBudgetWarningPercent;
    }
}
