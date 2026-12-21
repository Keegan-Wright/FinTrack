using FinanceTracker.Contracts.Forecasting;

namespace FinanceTracker.Tests.Unit.Client.Forecast;

/// <summary>
/// Forecasts for the Forecast page's tests.
/// </summary>
public static class Forecasts
{
    public static readonly Guid CurrentId = Guid.NewGuid();
    public static readonly Guid SaverId = Guid.NewGuid();
    public static readonly Guid RentId = Guid.NewGuid();

    /// <summary>
    /// From 14 March 2026 to the 20th with pay on the 18th. Rent out of the current account on the 15th, £100 moved to
    /// the saver on the 16th, the saver's interest on the 17th and food from the budget each day.
    /// </summary>
    public static CashFlowForecast Spring()
    {
        List<ForecastDay> days = [];
        decimal current = 1_000m;
        decimal saver = 5_000m;

        for (int day = 14; day <= 20; day++)
        {
            List<ForecastDayItem> items = [Item("Food", -10m, ForecastItemKind.Budget, CurrentId)];

            if (day == 15)
            {
                items.Add(Item("Rent", -800m, ForecastItemKind.Bill, CurrentId, sourceId: RentId));
            }

            if (day == 16)
            {
                items.Add(Item("Saving", -100m, ForecastItemKind.PaydaySplit, CurrentId, SaverId));
                saver += 100m;
            }

            if (day == 17)
            {
                items.Add(Item("Interest", 5m, ForecastItemKind.StandingOrder, SaverId));
                saver += 5m;
            }

            if (day == 18)
            {
                items.Add(Item("Pay", 2_000m, ForecastItemKind.Pay, CurrentId));
            }

            current += items.Where(static x => x.AccountId == CurrentId).Sum(static x => x.Amount);

            days.Add(new ForecastDay
            {
                Date = new DateOnly(2026, 3, day),
                Balance = current + saver,
                SpendableBalance = current,
                Accounts =
                [
                    new ForecastAccountBalance { AccountId = CurrentId, Balance = current },
                    new ForecastAccountBalance { AccountId = SaverId, Balance = saver }
                ],
                Items = items
            });
        }

        return new CashFlowForecast
        {
            Accounts =
            [
                new ForecastAccount { AccountId = CurrentId, Name = "Current", IsSavings = false },
                new ForecastAccount { AccountId = SaverId, Name = "Saver", IsSavings = true }
            ],
            Days = days,
            NextPayday = new DateOnly(2026, 3, 18),
            SpendUntil = new DateOnly(2026, 3, 17),
            LowestSpendableBalance = 50m,
            LowestSpendableOn = new DateOnly(2026, 3, 16),
            SafeToSpendPerDay = 12.5m
        };
    }

    private static ForecastDayItem Item(string name, decimal amount, ForecastItemKind kind, Guid accountId,
        Guid? movedTo = null, Guid? sourceId = null) =>
        new()
        {
            Name = name, Amount = amount, Kind = kind, AccountId = accountId, MovedToAccountId = movedTo,
            SourceId = sourceId
        };
}
