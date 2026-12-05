using System.ComponentModel;

namespace FinanceTracker.Contracts.Forecasting;

/// <summary>
/// A what if to save by name. Validate it with <see cref="Validation.SaveForecastScenarioValidator"/>.
/// </summary>
public class SaveForecastScenario
{
    /// <summary>
    /// What the user calls it.
    /// </summary>
    [Description("What the user calls the what if")]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// What it tries, in order, at least one.
    /// </summary>
    [Description("What the what if tries, in order")]
    public List<ScenarioChange> Changes { get; set; } = [];
}
