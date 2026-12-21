using System.ComponentModel;
using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.Services;

namespace FinanceTracker.Ai.Tools.Budgets;

/// <summary>
/// Tools for the user's budgets.
/// </summary>
/// <param name="budgetsService">Reads the budgets, the same as the budgets page.</param>
/// <param name="classificationService">Reads the tags.</param>
/// <param name="pageLinks">Makes the links to the pages its results can be checked on.</param>
public sealed class BudgetTools(IBudgetsService budgetsService,
    IClassificationService classificationService, PageLinks pageLinks)
{
    /// <summary>
    /// Goes with a month without any budgets.
    /// </summary>
    private const string NoBudgets =
        "No monthly budgets had started by then, so there's nothing to compare the spending with. Say that.";

    /// <summary>
    /// Goes with no one-off budgets.
    /// </summary>
    private const string NoOneOffBudgets = "The user has no one-off budgets in FinTrack. Say that.";

    /// <summary>
    /// How each budget is doing in a month.
    /// </summary>
    /// <param name="year">The year.</param>
    /// <param name="month">The month.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    [AiTool("get_budgets")]
    [Description("Shows how each of the user's monthly budgets is doing in a month: what's available, spent and " +
        "left, whether spending is on pace, and the tags and accounts it covers. Budgets for a trip or a project " +
        "aren't in it, use get_one_off_budgets for those.")]
    public async Task<BudgetMonth> GetBudgetsAsync(
        [Description("The year, such as 2026.")] int year,
        [Description("The month, 1 to 12.")] int month,
        CancellationToken cancellationToken = default)
    {
        BudgetMonthOverview overview = await budgetsService.GetMonthAsync(year, month, cancellationToken);
        Dictionary<Guid, Budget> setUp = [];

        await foreach (Budget budget in budgetsService.GetBudgetsAsync(cancellationToken))
        {
            setUp[budget.Id] = budget;
        }

        Dictionary<Guid, string> tags = await TagNames.ReadAsync(classificationService, cancellationToken);

        List<BudgetSummary> budgets =
            overview.Budgets.ConvertAll(x => ToSummary(x, setUp.GetValueOrDefault(x.BudgetId), tags));

        return new BudgetMonth(overview.Start, overview.End, budgets, overview.Unbudgeted,
            pageLinks.For($"{ToolLinks.Budgets}{MonthLink.Write(overview.Month.Year, overview.Month.Month)}"))
        {
            Note = budgets.Count == 0 ? NoBudgets : null
        };
    }

    /// <summary>
    /// How each one-off budget is doing, or how it went.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    [AiTool("get_one_off_budgets")]
    [Description("Shows the user's one-off budgets, for a trip or a project with one total over its own days rather " +
        "than a monthly limit. Gives each one's days, total, what's spent and left, whether spending is on pace, " +
        "what's saved up for it, and the tags and accounts it covers. Those still to start and those that ended " +
        "are included.")]
    public async Task<OneOffBudgetsFound> GetOneOffBudgetsAsync(CancellationToken cancellationToken = default)
    {
        List<OneOffBudgetStatus> statuses = await budgetsService.GetOneOffStatusesAsync(cancellationToken);

        Dictionary<Guid, Budget> setUp = await budgetsService.GetOneOffBudgetsAsync(cancellationToken)
            .ToDictionaryAsync(static x => x.Id, cancellationToken: cancellationToken);

        Dictionary<Guid, string> tags = await TagNames.ReadAsync(classificationService, cancellationToken);

        List<OneOffBudgetSummary> budgets =
            statuses.ConvertAll(x => ToSummary(x, setUp.GetValueOrDefault(x.BudgetId), tags));

        return new OneOffBudgetsFound(budgets, pageLinks.For(ToolLinks.Budgets))
        {
            Note = budgets.Count == 0 ? NoOneOffBudgets : null
        };
    }

    /// <summary>
    /// What a model sees of a one-off budget. The pace is only given while it's running, when it means something.
    /// </summary>
    /// <param name="status">How it's doing.</param>
    /// <param name="budget">How it's set up, null when it isn't known.</param>
    /// <param name="tags">The names of the user's tags by id.</param>
    private static OneOffBudgetSummary ToSummary(OneOffBudgetStatus status, Budget? budget,
        IReadOnlyDictionary<Guid, string> tags)
    {
        bool isRunning = status.State == OneOffBudgetState.Running;
        bool hasGoal = status.SavingsGoalId is not null;
        bool isSavedFor = hasGoal && status.State == OneOffBudgetState.Upcoming;

        return new OneOffBudgetSummary(status.Name, status.State, status.StartsOn, status.EndsOn, status.Total,
            status.Spent, status.Remaining)
        {
            CountsFrom = status.CountsFrom,
            PaidBefore = status.PaidBefore,
            Pending = status.Pending,
            OnPace = isRunning ? status.OnPace : null,
            ExpectedByNow = isRunning ? status.ExpectedByNow : null,
            OnPaceFor = isRunning && status.GoingOver ? status.OnPaceFor : null,
            SavingsGoal = status.SavingsGoalName,
            Saved = hasGoal ? status.Saved : null,
            SaveEachMonth = isSavedFor ? status.SetAsidePerMonth : null,
            KeptOutOfMonthlyBudgets = budget?.OneOff?.KeepsOutOfMonthly ?? false,
            Tags = budget is null ? null : TagsOf(budget, tags),
            OnAccounts = budget?.AccountNames.Values.Distinct().ToList(),
            CoversNothing = status.CoversNothing,
            IsHousehold = status.IsHousehold,
            SharedBy = status.SharedBy
        };
    }

    /// <summary>
    /// What a model sees of a budget.
    /// </summary>
    /// <param name="status">How it's doing.</param>
    /// <param name="budget">How it's set up, null when it isn't known.</param>
    /// <param name="tags">The names of the user's tags by id.</param>
    private static BudgetSummary ToSummary(BudgetStatus status, Budget? budget,
        IReadOnlyDictionary<Guid, string> tags) =>
        new(status.Name, status.Available, status.Spent, status.Remaining, status.OnPace)
        {
            Limit = status.Limit,
            CarriedIn = status.CarriedIn,
            Pending = status.Pending,
            ExpectedByNow = status.ExpectedByNow,
            Rollover = budget?.RolloverMode,
            Tags = budget is null ? null : TagsOf(budget, tags),
            OnAccounts = budget?.AccountNames.Values.Distinct().ToList(),
            CoversNothing = status.CoversNothing,
            IsHousehold = status.IsHousehold,
            SharedBy = status.SharedBy
        };

    /// <summary>
    /// The tags a budget covers by name, those that were deleted left out.
    /// </summary>
    /// <param name="budget">The budget.</param>
    /// <param name="tags">The names of the user's tags by id.</param>
    private static List<string> TagsOf(Budget budget, IReadOnlyDictionary<Guid, string> tags)
    {
        List<string> names = [];

        foreach (Guid id in budget.TagIds)
        {
            // Another person's budget brings its own names
            if ((budget.TagNames.GetValueOrDefault(id) ?? tags.GetValueOrDefault(id)) is { } name)
            {
                names.Add(name);
            }
        }

        return names;
    }
}
