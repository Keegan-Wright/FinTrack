using FinanceTracker.Domain.Assets;
using FinanceTracker.Domain.Common;

namespace FinanceTracker.Domain.NetWorth.Projections;

/// <summary>
/// What a user's net worth projection assumes. When they were born and the age it runs to, inflation, how each kind
/// of asset grows, what they save, and the goal and one-off withdrawals they plan. One per user.
/// </summary>
public sealed class ProjectionSettings : AggregateRoot
{
    /// <summary>
    /// The age a projection runs to until the user chooses another.
    /// </summary>
    public const int DefaultTargetAge = 67;

    /// <summary>
    /// The youngest target age.
    /// </summary>
    public const int YoungestTargetAge = 18;

    /// <summary>
    /// The oldest target age.
    /// </summary>
    public const int OldestTargetAge = 100;

    /// <summary>
    /// Yearly inflation until the user chooses another, as a percentage.
    /// </summary>
    public const decimal DefaultInflation = 2;

    /// <summary>
    /// The lowest yearly inflation.
    /// </summary>
    public const decimal LowestInflation = -5;

    /// <summary>
    /// The highest yearly inflation.
    /// </summary>
    public const decimal HighestInflation = 20;

    /// <summary>
    /// The most withdrawals planned at once.
    /// </summary>
    public const int MostWithdrawals = 10;

    private readonly List<ProjectionWithdrawal> _withdrawals = [];

    [Obsolete("EF Use Only")]
    private ProjectionSettings()
    {
    }

    /// <param name="userId">The user they're for.</param>
    public ProjectionSettings(Guid userId) : base(userId)
    {
    }

    /// <summary>
    /// The month the user was born, as its first day. Null until they say.
    /// </summary>
    public DateOnly? BornIn { get; private set; }

    /// <summary>
    /// The age the projection runs to.
    /// </summary>
    public int TargetAge { get; private set; } = DefaultTargetAge;

    /// <summary>
    /// Yearly inflation, as a percentage. Taken off to show today's money.
    /// </summary>
    public decimal Inflation { get; private set; } = DefaultInflation;

    /// <summary>
    /// How each kind of asset grows.
    /// </summary>
    public ProjectionGrowthRates GrowthRates { get; private set; } = ProjectionGrowthRates.FollowingInflation;

    /// <summary>
    /// How far each kind of asset strays from its growth in a typical year.
    /// </summary>
    public ProjectionSwings Swings { get; private set; } = ProjectionSwings.AsTheyStart;

    /// <summary>
    /// The one-off amounts the user plans to take out, soonest first.
    /// </summary>
    public IReadOnlyList<ProjectionWithdrawal> Withdrawals => _withdrawals.AsReadOnly();

    /// <summary>
    /// The net worth the user would like, null for no goal. Set with <see cref="GoalAge"/>.
    /// </summary>
    public decimal? GoalAmount { get; private set; }

    /// <summary>
    /// The age they'd like it by, null for no goal.
    /// </summary>
    public int? GoalAge { get; private set; }

    /// <summary>
    /// Whether the goal leaves out the home and its mortgages, null for no goal.
    /// </summary>
    public bool? GoalLeavesHomeOut { get; private set; }

    /// <summary>
    /// The goal, null for none.
    /// </summary>
    public ProjectionGoal? Goal
    {
        get
        {
            if (GoalAmount is not { } amount || GoalAge is not { } age)
            {
                return null;
            }

            return new ProjectionGoal(amount, age, GoalLeavesHomeOut == true);
        }
    }

    /// <summary>
    /// What the user saves a month in today's money, null to work it out from their last 12 months.
    /// </summary>
    public decimal? MonthlySaving { get; private set; }

    /// <summary>
    /// Whether a debt's monthly payment is added to saving once it's paid off.
    /// </summary>
    public bool AddFreedPayments { get; private set; } = true;

    /// <summary>
    /// Whether what's added to assets each month stays the same instead of rising with inflation. Null on settings
    /// saved before it could be chosen, which rise.
    /// </summary>
    public bool? AddedStaysLevel { get; private set; }

    /// <summary>
    /// Changes when the user was born and the age the projection runs to.
    /// </summary>
    /// <param name="bornIn">Any day in the month they were born, null when they haven't said.</param>
    /// <param name="targetAge">The age it runs to.</param>
    public void ChangeAges(DateOnly? bornIn, int targetAge)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(targetAge, YoungestTargetAge);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(targetAge, OldestTargetAge);

        BornIn = bornIn is { } day ? new DateOnly(day.Year, day.Month, 1) : null;
        TargetAge = targetAge;
    }

    /// <summary>
    /// Changes yearly inflation and how each kind of asset grows.
    /// </summary>
    /// <param name="inflation">Yearly inflation, as a percentage.</param>
    /// <param name="growthRates">How each kind grows.</param>
    public void ChangeGrowth(decimal inflation, ProjectionGrowthRates growthRates)
    {
        ArgumentNullException.ThrowIfNull(growthRates);
        ArgumentOutOfRangeException.ThrowIfLessThan(inflation, LowestInflation);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(inflation, HighestInflation);

        Inflation = inflation;
        GrowthRates = growthRates;
    }

    /// <summary>
    /// Changes how far each kind of asset strays from its growth.
    /// </summary>
    /// <param name="swings">The swings.</param>
    public void ChangeSwings(ProjectionSwings swings)
    {
        ArgumentNullException.ThrowIfNull(swings);

        foreach (AssetKind kind in Enum.GetValues<AssetKind>())
        {
            ArgumentOutOfRangeException.ThrowIfNegative(swings.For(kind), nameof(swings));
            ArgumentOutOfRangeException.ThrowIfGreaterThan(swings.For(kind), ProjectionSwings.Highest, nameof(swings));
        }

        Swings = swings;
    }

    /// <summary>
    /// Changes the net worth the user would like by an age.
    /// </summary>
    /// <param name="goal">The goal, null for none.</param>
    public void ChangeGoal(ProjectionGoal? goal)
    {
        if (goal is not null)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(goal.Amount, nameof(goal));
            ArgumentOutOfRangeException.ThrowIfLessThan(goal.Age, YoungestTargetAge, nameof(goal));
            ArgumentOutOfRangeException.ThrowIfGreaterThan(goal.Age, OldestTargetAge, nameof(goal));
        }

        GoalAmount = goal?.Amount;
        GoalAge = goal?.Age;
        GoalLeavesHomeOut = goal?.LeavesHomeOut;
    }

    /// <summary>
    /// Replaces the one-off amounts the user plans to take out.
    /// </summary>
    /// <param name="withdrawals">The withdrawals, in any order.</param>
    public void ChangeWithdrawals(IReadOnlyCollection<ProjectionWithdrawal> withdrawals)
    {
        ArgumentNullException.ThrowIfNull(withdrawals);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(withdrawals.Count, MostWithdrawals, nameof(withdrawals));

        foreach (ProjectionWithdrawal withdrawal in withdrawals)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(withdrawal.Name, nameof(withdrawals));
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(withdrawal.Amount, nameof(withdrawals));
        }

        List<ProjectionWithdrawal> soonestFirst = withdrawals.OrderBy(static x => x.Age).ToList();
        _withdrawals.Clear();
        _withdrawals.AddRange(soonestFirst);
    }

    /// <summary>
    /// Changes what the user saves a month and whether paid off debts' payments are added to it.
    /// </summary>
    /// <param name="monthlySaving">What they save a month, null to work it out.</param>
    /// <param name="addFreedPayments">Whether paid off debts' payments are added.</param>
    public void ChangeSaving(decimal? monthlySaving, bool addFreedPayments)
    {
        MonthlySaving = monthlySaving;
        AddFreedPayments = addFreedPayments;
    }

    /// <summary>
    /// Changes whether what's added to assets each month rises with inflation.
    /// </summary>
    /// <param name="rises">Whether it rises, as opposed to staying the same.</param>
    public void ChangeAddedRises(bool rises) => AddedStaysLevel = !rises;
}
