using FinanceTracker.Contracts.Dashboard;

namespace FinanceTracker.Client.Components.Dashboard;

/// <summary>
/// How wide each card on the dashboard is drawn. Cards narrower than the page share a row in order. One left
/// without a neighbour that fits beside it widens to fill the row, so moving or hiding a card leaves no gaps.
/// </summary>
public static class DashboardCardWidths
{
    private const int Columns = 12;

    /// <summary>
    /// Each card's width, for <paramref name="cards"/> drawn in that order.
    /// </summary>
    /// <param name="cards">The cards drawn, first to last.</param>
    public static Dictionary<DashboardCard, DashboardCardWidth> For(IReadOnlyList<DashboardCard> cards)
    {
        ArgumentNullException.ThrowIfNull(cards);
        List<int> medium = Fill(cards.Select(static x => DashboardCardCatalogue.For(x).Medium).ToList());
        List<int> large = Fill(cards.Select(static x => DashboardCardCatalogue.For(x).Large).ToList());

        Dictionary<DashboardCard, DashboardCardWidth> widths = [];

        for (int index = 0; index < cards.Count; index++)
        {
            widths[cards[index]] = new DashboardCardWidth(medium[index], large[index]);
        }

        return widths;
    }

    /// <summary>
    /// The widths with each row's last card widened to fill it.
    /// </summary>
    /// <param name="widths">Each card's usual width, in order.</param>
    private static List<int> Fill(List<int> widths)
    {
        List<int> filled = widths.ToList();

        // How many of the current row's columns the cards so far take up
        int usedInRow = 0;

        for (int index = 0; index < filled.Count; index++)
        {
            bool fitsInRow = usedInRow + filled[index] <= Columns;

            if (usedInRow > 0 && !fitsInRow)
            {
                // This card starts the next row, so the one before it widens to the end of its row
                filled[index - 1] += Columns - usedInRow;
                usedInRow = 0;
            }

            usedInRow += filled[index];

            if (usedInRow == Columns)
            {
                // The row's full, the next card starts a new one
                usedInRow = 0;
            }
        }

        // The last row isn't full, so its last card widens to the end
        if (usedInRow > 0)
        {
            filled[^1] += Columns - usedInRow;
        }

        return filled;
    }
}
