using System.Globalization;
using FinanceTracker.Contracts.SettleUp;

namespace FinanceTracker.Client.Components.SettleUp;

/// <summary>
/// How settling up reads.
/// </summary>
public static class SettleUpText
{
    /// <summary>
    /// e.g. <c>Sam owes you £20.00</c>, <c>You owe Sam £20.00</c> or <c>You're square with Sam</c>.
    /// </summary>
    /// <param name="person">The person.</param>
    public static string Balance(SettleUpPerson person)
    {
        ArgumentNullException.ThrowIfNull(person);

        if (person.Balance > 0)
        {
            return $"{person.Name} owes you {Money(person.Balance)}";
        }

        if (person.Balance < 0)
        {
            return $"You owe {person.Name} {Money(-person.Balance)}";
        }

        return $"You're square with {person.Name}";
    }

    /// <summary>
    /// What an entry was, e.g. <c>TESCO</c>, <c>Sam paid you</c> or <c>You paid Sam</c>.
    /// </summary>
    /// <param name="person">Who it's with.</param>
    /// <param name="entry">The entry.</param>
    public static string What(SettleUpPerson person, SettleUpEntry entry)
    {
        ArgumentNullException.ThrowIfNull(person);
        ArgumentNullException.ThrowIfNull(entry);

        switch (entry.Kind)
        {
            case SettleUpEntryKind.TheyPaid:
                return $"{person.Name} paid you";
            case SettleUpEntryKind.YouPaid:
                return $"You paid {person.Name}";
            default:
                return entry.Description ?? "A shared payment";
        }
    }

    /// <summary>
    /// The line under an entry, e.g. <c>Their share of your payment, 3 December</c>, with its note and whether it
    /// settled on its own.
    /// </summary>
    /// <param name="person">Who it's with.</param>
    /// <param name="entry">The entry.</param>
    public static string Detail(SettleUpPerson person, SettleUpEntry entry)
    {
        ArgumentNullException.ThrowIfNull(person);
        ArgumentNullException.ThrowIfNull(entry);

        List<string> parts = [];

        switch (entry.Kind)
        {
            case SettleUpEntryKind.YouShared:
                parts.Add($"{person.Name}'s share of your payment");
                break;
            case SettleUpEntryKind.TheyShared:
                parts.Add($"Your share of {person.Name}'s payment");
                break;
            default:
                if (entry.Automatic)
                {
                    parts.Add("Settled up on its own");
                }
                else
                {
                    parts.Add("Settled up");
                }

                break;
        }

        parts.Add(Day(entry.On));

        if (entry.Note is not null)
        {
            parts.Add(entry.Note);
        }

        return string.Join(", ", parts);
    }

    /// <summary>
    /// How an entry moves the balance, e.g. <c>+£20.00</c> when it adds to what they owe the user.
    /// </summary>
    /// <param name="entry">The entry.</param>
    public static string Change(SettleUpEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        if (Adds(entry))
        {
            return $"+{Money(entry.Amount)}";
        }

        return $"−{Money(entry.Amount)}";
    }

    /// <summary>
    /// Whether an entry adds to what they owe the user, rather than to what the user owes them.
    /// </summary>
    /// <param name="entry">The entry.</param>
    public static bool Adds(SettleUpEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        return entry.Kind is SettleUpEntryKind.YouShared or SettleUpEntryKind.YouPaid;
    }

    /// <summary>
    /// A payment that may settle up, e.g. <c>SAM SMITH, £20.00 in on 5 December</c>.
    /// </summary>
    /// <param name="offer">The payment.</param>
    public static string Offer(SettlementOffer offer)
    {
        ArgumentNullException.ThrowIfNull(offer);

        string way = "in";

        if (offer.Direction == SettlementDirection.YouPaid)
        {
            way = "out";
        }

        return $"{offer.Description}, {Money(offer.Amount)} {way} on {Day(offer.On)}";
    }

    /// <summary>
    /// An amount as money in the current culture.
    /// </summary>
    /// <param name="amount">The amount.</param>
    public static string Money(decimal amount) => amount.ToString("C", CultureInfo.CurrentCulture);

    /// <summary>
    /// A day as the page says it, e.g. <c>3 December</c>.
    /// </summary>
    /// <param name="day">The day.</param>
    private static string Day(DateOnly day) => day.ToString("d MMMM", CultureInfo.CurrentCulture);
}
