using System.ComponentModel;

namespace FinanceTracker.Contracts.Forecasting;

/// <summary>
/// Changes to try on the forecast without saving them. Validate it with
/// <see cref="Validation.TryWhatIfValidator"/>.
/// </summary>
public class TryWhatIf
{
    /// <summary>
    /// What to try, in order.
    /// </summary>
    [Description("The changes to try, in order")]
    public List<ScenarioChange> Changes { get; set; } = [];
}
