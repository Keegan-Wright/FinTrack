using FinanceTracker.Domain.Common;

namespace FinanceTracker.Domain.Budgeting;

/// <summary>
/// What makes a <see cref="Budget"/> a one-off, e.g. a trip from 1 to 14 June with £1,500 to spend. Its days are
/// calendar days, not pay periods, and both ends count.
/// </summary>
public sealed record OneOffBudgetDetails
{
    /// <param name="startsOn">Its first day.</param>
    /// <param name="endsOn">Its last day.</param>
    /// <param name="countsFrom">The first day spending counts towards it, e.g. when the flights were booked. Its first
    /// day or earlier.</param>
    /// <param name="total">What can be spent over all of it, 0 or more.</param>
    /// <param name="keepsOutOfMonthly">Whether what it counts stays out of monthly budgets while it counts.</param>
    /// <exception cref="DomainRuleException">It ends before it starts, or counts from after it starts.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The total is negative.</exception>
    public OneOffBudgetDetails(DateOnly startsOn, DateOnly endsOn, DateOnly countsFrom, decimal total,
        bool keepsOutOfMonthly)
    {
        if (endsOn < startsOn)
        {
            throw new DomainRuleException("A one-off budget can't end before it starts.");
        }

        if (countsFrom > startsOn)
        {
            throw new DomainRuleException("A one-off budget can only count spending from its first day or earlier.");
        }

        ArgumentOutOfRangeException.ThrowIfNegative(total);

        StartsOn = startsOn;
        EndsOn = endsOn;
        CountsFrom = countsFrom;
        Total = total;
        KeepsOutOfMonthly = keepsOutOfMonthly;
    }

    /// <summary>
    /// Its first day.
    /// </summary>
    public DateOnly StartsOn { get; }

    /// <summary>
    /// Its last day.
    /// </summary>
    public DateOnly EndsOn { get; }

    /// <summary>
    /// The first day spending counts towards it, <see cref="StartsOn"/> or earlier. What's spent before it starts is
    /// paid before, e.g. flights booked months ahead.
    /// </summary>
    public DateOnly CountsFrom { get; }

    /// <summary>
    /// What can be spent over all of it.
    /// </summary>
    public decimal Total { get; }

    /// <summary>
    /// Whether what it counts stays out of monthly budgets from <see cref="CountsFrom"/> to <see cref="EndsOn"/>, so a
    /// trip's meals don't count in an eating out budget too.
    /// </summary>
    public bool KeepsOutOfMonthly { get; }

    /// <summary>
    /// How many days it has, both ends included.
    /// </summary>
    public int Days => EndsOn.DayNumber - StartsOn.DayNumber + 1;

    /// <summary>
    /// Whether spending on <paramref name="day"/> counts towards it, from <see cref="CountsFrom"/> to
    /// <see cref="EndsOn"/>.
    /// </summary>
    /// <param name="day">The day, where the user is.</param>
    public bool Counts(DateOnly day) => day >= CountsFrom && day <= EndsOn;
}
