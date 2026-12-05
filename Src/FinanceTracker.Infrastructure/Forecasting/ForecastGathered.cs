using FinanceTracker.Domain.Forecasting;

namespace FinanceTracker.Infrastructure.Forecasting;

/// <summary>
/// What <see cref="ForecastService"/> gathered to forecast from, and what a what if needs besides.
/// </summary>
/// <param name="Inputs">What the forecast works from.</param>
/// <param name="Paydays">The paydays ahead.</param>
/// <param name="SpendingAccountId">The account spending comes out of, the pay account or the first that's neither
/// savings nor a card, null when there's none.</param>
/// <param name="BillIds">The bills, standing orders and direct debits that can be cancelled in a what if.</param>
internal sealed record ForecastGathered(
    ForecastInputs Inputs,
    IReadOnlyList<DateOnly> Paydays,
    Guid? SpendingAccountId,
    IReadOnlySet<Guid> BillIds);
