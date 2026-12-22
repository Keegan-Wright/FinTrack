using FinanceTracker.Contracts.Dashboard;

namespace FinanceTracker.Client.Components.Dashboard;

/// <summary>
/// The dashboard's cards in the user's order, and which are shown. Built from what they saved, with any card they
/// haven't placed, e.g. one added since, at the end and shown.
/// </summary>
public sealed class DashboardArrangement
{
    private readonly List<DashboardCard> _order;
    private readonly HashSet<DashboardCard> _hidden;

    /// <param name="order">Every card, first to last.</param>
    /// <param name="hidden">The cards hidden.</param>
    private DashboardArrangement(IEnumerable<DashboardCard> order, IEnumerable<DashboardCard> hidden)
    {
        _order = order.ToList();
        _hidden = hidden.ToHashSet();
    }

    /// <summary>
    /// How a new user sees the dashboard, every card in its usual place.
    /// </summary>
    public static DashboardArrangement Default =>
        new(DashboardCardCatalogue.All.Select(static x => x.Card), []);

    /// <summary>
    /// Every card, first to last.
    /// </summary>
    public IReadOnlyList<DashboardCard> Order => _order;

    /// <summary>
    /// The cards shown, first to last.
    /// </summary>
    public IEnumerable<DashboardCard> Shown => _order.Where(IsShown);

    /// <summary>
    /// Whether it's how a new user sees the dashboard.
    /// </summary>
    public bool IsDefault => _hidden.Count == 0 && _order.SequenceEqual(Default.Order);

    /// <summary>
    /// The arrangement <paramref name="saved"/> describes. Cards it doesn't place go at the end, in their usual
    /// order, shown.
    /// </summary>
    /// <param name="saved">What the user saved, both lists empty when they haven't.</param>
    public static DashboardArrangement From(DashboardCards saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        List<DashboardCard> order = saved.Order.Distinct().Where(Enum.IsDefined).ToList();

        foreach (DashboardCardInfo card in DashboardCardCatalogue.All)
        {
            if (!order.Contains(card.Card))
            {
                order.Add(card.Card);
            }
        }

        return new DashboardArrangement(order, saved.Hidden.Where(order.Contains));
    }

    /// <summary>
    /// A copy to change, leaving this one as it is.
    /// </summary>
    public DashboardArrangement Copy() => new(_order, _hidden);

    /// <summary>
    /// Whether <paramref name="card"/> is shown.
    /// </summary>
    /// <param name="card">The card.</param>
    public bool IsShown(DashboardCard card) => !_hidden.Contains(card);

    /// <summary>
    /// Shows or hides <paramref name="card"/>.
    /// </summary>
    /// <param name="card">The card.</param>
    /// <param name="shown">Whether it's shown.</param>
    public void Show(DashboardCard card, bool shown)
    {
        if (shown)
        {
            _hidden.Remove(card);
        }
        else
        {
            _hidden.Add(card);
        }
    }

    /// <summary>
    /// Moves <paramref name="card"/> to <paramref name="toIndex"/>, kept within the list.
    /// </summary>
    /// <param name="card">The card.</param>
    /// <param name="toIndex">Where it goes.</param>
    public void Move(DashboardCard card, int toIndex)
    {
        int fromIndex = _order.IndexOf(card);

        if (fromIndex < 0)
        {
            return;
        }

        _order.RemoveAt(fromIndex);
        _order.Insert(Math.Clamp(toIndex, 0, _order.Count), card);
    }

    /// <summary>
    /// What's saved for it.
    /// </summary>
    public DashboardCards ToCards() => new()
    {
        Order = _order.ToList(),
        Hidden = _order.Where(x => _hidden.Contains(x)).ToList()
    };
}
