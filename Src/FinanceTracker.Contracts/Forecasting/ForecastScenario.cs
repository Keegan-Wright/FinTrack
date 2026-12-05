using System.ComponentModel;

namespace FinanceTracker.Contracts.Forecasting;

/// <summary>
/// A what if the user saved by name to come back to.
/// </summary>
public class ForecastScenario
{
    /// <summary>
    /// Its id.
    /// </summary>
    [Description("The what if's id")]
    public Guid Id { get; init; }

    /// <summary>
    /// What the user calls it.
    /// </summary>
    [Description("What the user calls the what if")]
    public required string Name { get; init; }

    /// <summary>
    /// What it tries, in order.
    /// </summary>
    [Description("What the what if tries, in order")]
    public List<ScenarioChange> Changes { get; init; } = [];
}
