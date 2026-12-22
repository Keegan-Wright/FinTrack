using System.Globalization;
using FinanceTracker.Contracts.MoneyOwed;

namespace FinanceTracker.Client.Components.MoneyOwed;

/// <summary>
/// How money expected back reads.
/// </summary>
public static class MoneyOwedText
{
    /// <summary>
    /// e.g. <c>£30.00 from Sam</c>, or <c>£30.00 back</c> when who from isn't said.
    /// </summary>
    /// <param name="owed">The money expected back.</param>
    public static string What(OwedMoney owed)
    {
        ArgumentNullException.ThrowIfNull(owed);

        string money = Money(owed.Amount);

        if (owed.From is null)
        {
            return $"{money} back";
        }

        return $"{money} from {owed.From}";
    }

    /// <summary>
    /// e.g. <c>For CONCERT TICKETS, £60.00 on 1 December</c>.
    /// </summary>
    /// <param name="owed">The money expected back.</param>
    public static string For(OwedMoney owed)
    {
        ArgumentNullException.ThrowIfNull(owed);

        return $"For {owed.Description}, {Money(owed.Paid)} on {Day(owed.PaidOn)}";
    }

    /// <summary>
    /// Where it's got to, e.g. <c>Due back by 15 December</c>, <c>Was due back by 15 December</c>, <c>Came in on 10
    /// December as SAM SMITH</c> or <c>Ticked off on 10 December</c>.
    /// </summary>
    /// <param name="owed">The money expected back.</param>
    public static string State(OwedMoney owed)
    {
        ArgumentNullException.ThrowIfNull(owed);

        if (owed.BackOn is { } backOn)
        {
            if (owed.TickedOff)
            {
                return $"Ticked off on {Day(backOn)}";
            }

            if (owed.BackDescription is not null)
            {
                return $"Came in on {Day(backOn)} as {owed.BackDescription}";
            }

            return $"Came in on {Day(backOn)}";
        }

        if (owed.IsLate)
        {
            return $"Was due back by {Day(owed.DueOn)}";
        }

        return $"Due back by {Day(owed.DueOn)}";
    }

    /// <summary>
    /// What the page says once it's saved, e.g. <c>Watching for £30.00 from Sam</c>, or that it's already in.
    /// </summary>
    /// <param name="owed">The money expected back, as saved.</param>
    public static string Saved(OwedMoney owed)
    {
        ArgumentNullException.ThrowIfNull(owed);

        if (owed.BackOn is not null)
        {
            return $"{What(owed)} has already come in";
        }

        return $"Watching for {What(owed)}";
    }

    /// <summary>
    /// Money in to choose from, e.g. <c>SAM SMITH, £30.00 on 10 December</c>.
    /// </summary>
    /// <param name="choice">The money in.</param>
    public static string Choice(MoneyInChoice choice)
    {
        ArgumentNullException.ThrowIfNull(choice);

        return $"{choice.Description}, {Money(choice.Amount)} on {Day(choice.On)}";
    }

    /// <summary>
    /// An amount as money in the current culture.
    /// </summary>
    private static string Money(decimal amount) => amount.ToString("C", CultureInfo.CurrentCulture);

    /// <summary>
    /// A day as the list says it, e.g. <c>15 December</c>.
    /// </summary>
    private static string Day(DateOnly day) => day.ToString("d MMMM", CultureInfo.CurrentCulture);
}
