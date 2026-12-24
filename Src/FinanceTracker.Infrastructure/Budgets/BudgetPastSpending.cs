using System.Globalization;
using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Domain.PayPeriods;
using FinanceTracker.Infrastructure.Caching;
using FinanceTracker.Infrastructure.Common.Persistence;
using FinanceTracker.Infrastructure.Sharing;
using DomainBudget = FinanceTracker.Domain.Budgeting.Budget;
using DomainRolloverMode = FinanceTracker.Domain.Budgeting.RolloverMode;

namespace FinanceTracker.Infrastructure.Budgets;

/// <summary>
/// What budgets carrying what's left over spent in finished months, cached, so a month only reads its own
/// transactions. Worked out the same way as the month itself, see <see cref="BudgetCalculator.SpentByMonth"/>.
/// </summary>
internal static class BudgetPastSpending
{
    /// <summary>
    /// What's in the cache's key besides the user and the data versions.
    /// </summary>
    private const string NamePrefix = "budget-spent";

    /// <summary>
    /// The last finished month, the one before today's period.
    /// </summary>
    /// <param name="workings">The user's periods, time zone and today.</param>
    internal static BudgetMonth LastFinished(BudgetWorkings workings)
    {
        PayPeriod current = workings.Calendar.Containing(workings.Today);

        return BudgetCalculator.MonthOf(current.Start.AddDays(-1), workings.Calendar);
    }

    /// <summary>
    /// Those of <paramref name="budgets"/> carrying what's left over that had started by
    /// <paramref name="lastFinished"/>, whose finished months <see cref="ForAsync"/> works out.
    /// </summary>
    /// <param name="budgets">The budgets the user sees.</param>
    /// <param name="lastFinished">The last finished month, see <see cref="LastFinished"/>.</param>
    internal static List<VisibleItem<DomainBudget>> Carrying(IEnumerable<VisibleItem<DomainBudget>> budgets,
        BudgetMonth lastFinished) =>
        budgets
            .Where(static x => !x.Item.IsOneOff && x.Item.RolloverMode != DomainRolloverMode.None)
            .Where(x => x.Item.FirstMonth <= lastFinished)
            .ToList();

    /// <summary>
    /// What each of <paramref name="carrying"/> spent in every finished month, see <see cref="LastFinished"/>, by
    /// budget, then month. Cached for the user, against the data versions of everyone whose data can reach them, see
    /// <see cref="UserCircles"/>, and today's period, so it's worked out again once a period ends.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="cache">The cache.</param>
    /// <param name="userId">The user looking.</param>
    /// <param name="budgets">The budgets they see, monthly and one-off.</param>
    /// <param name="carrying">Those to work out, see <see cref="Carrying"/>.</param>
    /// <param name="sharing">How each of <paramref name="carrying"/> is shared.</param>
    /// <param name="views">What each budget owner sees, from <see cref="BudgetTransactions.ViewsAsync"/>.</param>
    /// <param name="isJustMe">Whether Just me was applied to <paramref name="budgets"/>, as some callers ignore
    /// it and see more.</param>
    /// <param name="workings">The user's periods, time zone and today.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    internal static async Task<Dictionary<Guid, Dictionary<BudgetMonth, decimal>>> ForAsync(
        FinanceTrackerContext context, IUserResultCache cache, Guid userId, List<VisibleItem<DomainBudget>> budgets,
        List<VisibleItem<DomainBudget>> carrying, Dictionary<Guid, BudgetSharing> sharing,
        IReadOnlyDictionary<Guid, AccountsInView> views, bool isJustMe, BudgetWorkings workings,
        CancellationToken cancellationToken)
    {
        if (carrying.Count == 0)
        {
            return [];
        }

        PayPeriod current = workings.Calendar.Containing(workings.Today);
        BudgetMonth lastFinished = LastFinished(workings);

        HashSet<Guid> dataOwners = await UserCircles.ForAsync(context, userId, cancellationToken);

        // Today's period in the name, so a new period, or a pay day moving it, starts afresh. Just me sees fewer
        // budgets, so it's kept apart
        string view = isJustMe ? "just-me" : "everyone";
        string name = string.Create(CultureInfo.InvariantCulture, $"{NamePrefix}.{view}.{current.Start:yyyyMMdd}");

        List<PastBudgetMonth> past = await cache.GetOrCreateAsync(userId, dataOwners, name,
            BudgetCacheJsonContext.Default.ListPastBudgetMonth,
            token => WorkOutAsync(context, userId, budgets, carrying, sharing, views, lastFinished, workings, token),
            cancellationToken);

        return past
            .GroupBy(static x => x.BudgetId)
            .ToDictionary(static x => x.Key,
                static x => x.ToDictionary(static month => new BudgetMonth(month.Year, month.Month),
                    static month => month.Spent));
    }

    /// <summary>
    /// Reads the transactions <paramref name="carrying"/> count up to the end of <paramref name="lastFinished"/> and
    /// works out what each spent in every month to it.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="userId">The user looking.</param>
    /// <param name="budgets">The budgets they see, for what one-off budgets keep out.</param>
    /// <param name="carrying">The budgets carrying what's left over that started by then.</param>
    /// <param name="sharing">How each monthly budget is shared.</param>
    /// <param name="views">What each budget owner sees.</param>
    /// <param name="lastFinished">The last finished month.</param>
    /// <param name="workings">The user's periods, time zone and today.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async ValueTask<List<PastBudgetMonth>> WorkOutAsync(FinanceTrackerContext context, Guid userId,
        List<VisibleItem<DomainBudget>> budgets, List<VisibleItem<DomainBudget>> carrying,
        Dictionary<Guid, BudgetSharing> sharing, IReadOnlyDictionary<Guid, AccountsInView> views,
        BudgetMonth lastFinished, BudgetWorkings workings, CancellationToken cancellationToken)
    {
        Dictionary<Guid, BudgetSpending> spending = await BudgetTransactions.SpendingAsync(context, userId, carrying,
            sharing, views, carried => BudgetTransactions.DaysThrough(carried, lastFinished, workings.Calendar),
            cancellationToken);

        OneOffBudgetKeepOut keepOut = new(budgets.Select(static x => x.Item));
        List<PastBudgetMonth> past = [];

        foreach (DomainBudget budget in carrying.Select(static x => x.Item))
        {
            BudgetSpending spent = spending[budget.Id];

            Dictionary<BudgetMonth, decimal> byMonth = BudgetCalculator.SpentByMonth(budget, spent.Transactions,
                lastFinished, workings.TimeZone, workings.Calendar, spent.ShownCopies, keepOut);

            past.AddRange(byMonth.Select(x => new PastBudgetMonth(budget.Id, x.Key.Year, x.Key.Month, x.Value)));
        }

        return past;
    }
}
