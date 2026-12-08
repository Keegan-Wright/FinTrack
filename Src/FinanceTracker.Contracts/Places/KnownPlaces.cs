using System.ComponentModel;

namespace FinanceTracker.Contracts.Places;

/// <summary>
/// Every place the user's transactions were at, as they name them, see
/// <see cref="Services.IPlacesService.GetKnownPlacesAsync"/>.
/// </summary>
public class KnownPlaces
{
    /// <summary>
    /// The places' names, in order.
    /// </summary>
    [Description("The places' names, in order")]
    public IList<string> Names { get; init; } = [];
}
