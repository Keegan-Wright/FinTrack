using FinanceTracker.Domain.Common;

namespace FinanceTracker.Domain.NetWorth.Projections;

/// <summary>
/// What a user's net worth projection assumes. When they were born and the age it runs to, inflation, how each kind
/// of asset grows, and what they save. One per user.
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
    /// What the user saves a month in today's money, null to work it out from their last 12 months.
    /// </summary>
    public decimal? MonthlySaving { get; private set; }

    /// <summary>
    /// Whether a debt's monthly payment is added to saving once it's paid off.
    /// </summary>
    public bool AddFreedPayments { get; private set; } = true;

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
    /// Changes what the user saves a month and whether paid off debts' payments are added to it.
    /// </summary>
    /// <param name="monthlySaving">What they save a month, null to work it out.</param>
    /// <param name="addFreedPayments">Whether paid off debts' payments are added.</param>
    public void ChangeSaving(decimal? monthlySaving, bool addFreedPayments)
    {
        MonthlySaving = monthlySaving;
        AddFreedPayments = addFreedPayments;
    }
}
