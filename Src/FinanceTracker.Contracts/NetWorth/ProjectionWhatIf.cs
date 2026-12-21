namespace FinanceTracker.Contracts.NetWorth;

/// <summary>
/// A change to try on the projection without saving it.
/// </summary>
public class ProjectionWhatIf
{
    /// <summary>
    /// The most a month a what if can add or take off.
    /// </summary>
    public const decimal MostExtraSaving = 1_000_000;

    /// <summary>
    /// The most years a what if can move the target age.
    /// </summary>
    public const int MostYears = 30;

    /// <summary>
    /// None, the projection as saved.
    /// </summary>
    public static ProjectionWhatIf None { get; } = new();

    /// <summary>
    /// Saved a month on top of what's saved now, negative for less.
    /// </summary>
    public decimal ExtraMonthlySaving { get; init; }

    /// <summary>
    /// Years added to the target age, negative for earlier.
    /// </summary>
    public int YearsLater { get; init; }

    /// <summary>
    /// Whether it changes anything.
    /// </summary>
    public bool IsNone => ExtraMonthlySaving == 0 && YearsLater == 0;

    /// <summary>
    /// Whether the change is within <see cref="MostExtraSaving"/> and <see cref="MostYears"/> either way.
    /// </summary>
    public bool IsWithinLimits => Math.Abs(ExtraMonthlySaving) <= MostExtraSaving && Math.Abs(YearsLater) <= MostYears;
}
