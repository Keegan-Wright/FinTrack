using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Places;

namespace FinanceTracker.Domain.UnusualActivity;

/// <summary>
/// When the user first paid at each place, so a payment can be told apart as the first there. Places are named as the
/// user names them, see <see cref="PlaceNamer"/>, so a renamed or merged place is one.
/// </summary>
public sealed class PlaceHistory
{
    private readonly PlaceNamer _places;
    private readonly Dictionary<string, (DateTime At, Guid Id)> _firstPaid = [];

    /// <param name="payments">Everything the user can see, money in and transfers left out here.</param>
    /// <param name="places">How the user names places.</param>
    public PlaceHistory(IEnumerable<ITransactionFacts> payments, PlaceNamer places)
    {
        ArgumentNullException.ThrowIfNull(payments);
        ArgumentNullException.ThrowIfNull(places);

        _places = places;

        foreach (ITransactionFacts payment in payments)
        {
            if (payment.Amount >= 0 || !payment.CountsAsIncomeOrSpending)
            {
                continue;
            }

            string key = KeyOf(payment.Description);

            if (!_firstPaid.TryGetValue(key, out (DateTime At, Guid Id) first) || IsBefore(payment, first))
            {
                _firstPaid[key] = (payment.OccurredAt, payment.Id);
            }
        }
    }

    /// <summary>
    /// Whether <paramref name="payment"/> is the first time the user paid at its place. Two payments at the same
    /// moment go by id, so only one of them is first.
    /// </summary>
    /// <param name="payment">The payment, one of those the history was made from.</param>
    public bool IsFirstVisit(BankTransaction payment)
    {
        ArgumentNullException.ThrowIfNull(payment);

        if (!_firstPaid.TryGetValue(KeyOf(payment.Description), out (DateTime At, Guid Id) first))
        {
            return true;
        }

        return first.Id == payment.Id;
    }

    /// <summary>
    /// The place's name, as the user names it.
    /// </summary>
    /// <param name="payment">The payment.</param>
    public string PlaceOf(BankTransaction payment)
    {
        ArgumentNullException.ThrowIfNull(payment);

        return _places.NameOf(payment.Description);
    }

    /// <summary>
    /// What a payment's place is known by.
    /// </summary>
    /// <param name="description">The bank's description.</param>
    private string KeyOf(string description) => PlaceNames.Key(_places.NameOf(description));

    /// <summary>
    /// Whether <paramref name="payment"/> came before the first one seen so far.
    /// </summary>
    private static bool IsBefore(ITransactionFacts payment, (DateTime At, Guid Id) first)
    {
        if (payment.OccurredAt != first.At)
        {
            return payment.OccurredAt < first.At;
        }

        return payment.Id.CompareTo(first.Id) < 0;
    }
}
