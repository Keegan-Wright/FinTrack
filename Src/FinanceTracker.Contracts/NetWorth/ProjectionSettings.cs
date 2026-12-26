using System.ComponentModel;

namespace FinanceTracker.Contracts.NetWorth;

/// <summary>
/// What the user's net worth projection assumes.
/// </summary>
public class ProjectionSettings
{
    /// <summary>
    /// The age a projection runs to until the user chooses another.
    /// </summary>
    public const int DefaultTargetAge = 67;

    /// <summary>
    /// Yearly inflation until the user chooses another.
    /// </summary>
    public const decimal DefaultInflation = 2;

    /// <summary>
    /// The month the user was born, as its first day. Null until they say.
    /// </summary>
    [Description("The month the user was born, empty until they say")]
    public DateOnly? BornIn { get; set; }

    /// <summary>
    /// The age the projection runs to.
    /// </summary>
    [Description("The age the projection runs to")]
    public int TargetAge { get; set; } = DefaultTargetAge;

    /// <summary>
    /// Yearly inflation as a percentage, taken off to show today's money.
    /// </summary>
    [Description("Yearly inflation as a percentage, taken off to show today's money")]
    public decimal Inflation { get; set; } = DefaultInflation;

    /// <summary>
    /// The growth for each kind of asset. A kind left out follows inflation.
    /// </summary>
    [Description("The growth for each kind of asset, a kind left out following inflation")]
    public List<ProjectionGrowthRate> GrowthRates { get; set; } = [];

    /// <summary>
    /// What the user saves a month in today's money, null to work it out from their last 12 months.
    /// </summary>
    [Description("What the user saves a month, empty to work it out from the last 12 months")]
    public decimal? MonthlySaving { get; set; }

    /// <summary>
    /// Whether a debt's monthly payment is added to saving once it's paid off.
    /// </summary>
    [Description("Whether a debt's monthly payment is added to saving once it's paid off")]
    public bool AddFreedPayments { get; set; } = true;

    /// <summary>
    /// Whether what's added to assets each month rises with inflation, as opposed to staying the same.
    /// </summary>
    [Description("Whether what's added to assets each month rises with inflation")]
    public bool AddedRises { get; set; } = true;

    /// <summary>
    /// The net worth the user would like by an age, null for no goal.
    /// </summary>
    [Description("The net worth to have by an age, empty for no goal")]
    public ProjectionGoal? Goal { get; set; }

    /// <summary>
    /// The one-off amounts the user plans to take out, soonest first.
    /// </summary>
    [Description("The one-off amounts to take out")]
    public List<ProjectionWithdrawal> Withdrawals { get; set; } = [];

    /// <summary>
    /// A copy to change without changing these.
    /// </summary>
    public ProjectionSettings Copy() => new()
    {
        BornIn = BornIn,
        TargetAge = TargetAge,
        Inflation = Inflation,
        GrowthRates = GrowthRates
            .Select(static x => new ProjectionGrowthRate { Kind = x.Kind, Rate = x.Rate, Swing = x.Swing })
            .ToList(),
        MonthlySaving = MonthlySaving,
        AddFreedPayments = AddFreedPayments,
        AddedRises = AddedRises,
        Goal = Goal is null
            ? null
            : new ProjectionGoal { Amount = Goal.Amount, Age = Goal.Age, LeavesHomeOut = Goal.LeavesHomeOut },
        Withdrawals = Withdrawals
            .Select(static x => new ProjectionWithdrawal
            {
                Name = x.Name,
                Amount = x.Amount,
                Age = x.Age,
                TakenFrom = x.TakenFrom,
                IsKeptAsCash = x.IsKeptAsCash
            })
            .ToList()
    };
}
