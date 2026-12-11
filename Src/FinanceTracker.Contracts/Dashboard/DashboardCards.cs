using System.ComponentModel;

namespace FinanceTracker.Contracts.Dashboard;

/// <summary>
/// How the user arranged their dashboard. Both lists are empty until they change it. A card missing from
/// <see cref="Order"/>, e.g. one added since, goes at the end, shown. Validated by
/// <see cref="Validation.DashboardCardsValidator"/>.
/// </summary>
public class DashboardCards
{
    /// <summary>
    /// The cards, first to last.
    /// </summary>
    [Description("The cards, first to last")]
    public List<DashboardCard> Order { get; set; } = [];

    /// <summary>
    /// The cards the user hid, each also in <see cref="Order"/>.
    /// </summary>
    [Description("The cards the user hid")]
    public List<DashboardCard> Hidden { get; set; } = [];
}
