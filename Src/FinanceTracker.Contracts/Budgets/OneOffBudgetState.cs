using System.Text.Json.Serialization;

namespace FinanceTracker.Contracts.Budgets;

/// <summary>
/// Where a one-off budget is in its days.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<OneOffBudgetState>))]
public enum OneOffBudgetState
{
    /// <summary>
    /// Its first day is still to come. What's paid ahead can already count.
    /// </summary>
    Upcoming = 1,

    /// <summary>
    /// Today is one of its days, the first and last included.
    /// </summary>
    Running = 2,

    /// <summary>
    /// Its last day has passed.
    /// </summary>
    Ended = 3
}
