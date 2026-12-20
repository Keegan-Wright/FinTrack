namespace FinanceTracker.Infrastructure.Exports.Pdf;

/// <summary>
/// A one-off budget in a <see cref="OneOffBudgetsTable"/>.
/// </summary>
/// <param name="Name">The budget's name.</param>
/// <param name="StartsOn">Its first day.</param>
/// <param name="EndsOn">Its last day.</param>
/// <param name="Total">What can be spent over all of it.</param>
/// <param name="Spent">What's been spent over all of it.</param>
/// <param name="Left">What's left, less than 0 once it's over.</param>
internal sealed record OneOffBudgetsTableRow(
    string Name,
    DateOnly StartsOn,
    DateOnly EndsOn,
    decimal Total,
    decimal Spent,
    decimal Left);
