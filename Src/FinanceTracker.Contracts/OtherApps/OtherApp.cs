using System.Text.Json.Serialization;

namespace FinanceTracker.Contracts.OtherApps;

/// <summary>
/// Another money app the user can bring their history from, or take it to.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<OtherApp>))]
public enum OtherApp
{
    /// <summary>
    /// Actual Budget, by its own budget file.
    /// </summary>
    Actual = 1,

    /// <summary>
    /// Firefly III, by its CSV exports.
    /// </summary>
    Firefly = 2,

    /// <summary>
    /// YNAB, by its plan export.
    /// </summary>
    Ynab = 3
}
