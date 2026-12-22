using FinanceTracker.Domain.Common;

namespace FinanceTracker.Domain.Dashboard;

/// <summary>
/// How a user arranged their dashboard, the order of its cards and those they hid. One per user. Cards are kept by
/// name, so one the app no longer has is left out when read.
/// </summary>
public sealed class DashboardLayout : AggregateRoot
{
    /// <summary>
    /// The most cards a layout can hold.
    /// </summary>
    public const int MostCards = 50;

    /// <summary>
    /// The longest a card's name can be.
    /// </summary>
    public const int MaxCardLength = 50;

    private readonly List<string> _order = [];
    private readonly List<string> _hidden = [];

    [Obsolete("EF Use Only")]
    private DashboardLayout()
    {
    }

    /// <param name="userId">Whose it is.</param>
    public DashboardLayout(Guid userId) : base(userId)
    {
    }

    /// <summary>
    /// The cards, first to last.
    /// </summary>
    public IReadOnlyList<string> Order => _order.AsReadOnly();

    /// <summary>
    /// The cards the user hid, each also in <see cref="Order"/>.
    /// </summary>
    public IReadOnlyList<string> Hidden => _hidden.AsReadOnly();

    /// <summary>
    /// Puts the cards in <paramref name="order"/>, hiding <paramref name="hidden"/>.
    /// </summary>
    /// <param name="order">Every card, first to last.</param>
    /// <param name="hidden">The cards to hide.</param>
    /// <exception cref="ArgumentException">A card's blank, too long or there twice, there are too many, or a
    /// hidden one isn't in the order.</exception>
    public void Arrange(IReadOnlyCollection<string> order, IReadOnlyCollection<string> hidden)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(hidden);
        CheckCards(order, nameof(order));
        CheckCards(hidden, nameof(hidden));

        string? missing = hidden.FirstOrDefault(x => !order.Contains(x, StringComparer.Ordinal));

        if (missing is not null)
        {
            throw new ArgumentException($"{missing} is hidden but not in the order.", nameof(hidden));
        }

        _order.Clear();
        _order.AddRange(order);

        _hidden.Clear();
        _hidden.AddRange(hidden);
    }

    /// <summary>
    /// Checks <paramref name="cards"/> are each named, short enough, there once, and not too many.
    /// </summary>
    /// <param name="cards">The cards.</param>
    /// <param name="parameterName">Which argument they are, for the exception.</param>
    private static void CheckCards(IReadOnlyCollection<string> cards, string parameterName)
    {
        if (cards.Count > MostCards)
        {
            throw new ArgumentException($"A dashboard has at most {MostCards} cards.", parameterName);
        }

        HashSet<string> seen = new(StringComparer.Ordinal);

        foreach (string card in cards)
        {
            if (string.IsNullOrWhiteSpace(card) || card.Length > MaxCardLength)
            {
                throw new ArgumentException($"A card needs a name of up to {MaxCardLength} characters.", parameterName);
            }

            if (!seen.Add(card))
            {
                throw new ArgumentException($"{card} is there twice.", parameterName);
            }
        }
    }
}
