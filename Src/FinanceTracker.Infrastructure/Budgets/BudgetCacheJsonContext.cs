using System.Text.Json.Serialization;

namespace FinanceTracker.Infrastructure.Budgets;

/// <summary>
/// Writes what budgets spent in finished months for the cache.
/// </summary>
[JsonSerializable(typeof(List<PastBudgetMonth>))]
internal sealed partial class BudgetCacheJsonContext : JsonSerializerContext;
