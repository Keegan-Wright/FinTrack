using System.Text.Json.Serialization;

namespace FinanceTracker.Contracts.Forecasting;

/// <summary>
/// What a <see cref="ScenarioChange"/> tries.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<ScenarioChangeKind>))]
public enum ScenarioChangeKind
{
    /// <summary>
    /// A bill, standing order or direct debit stopped from today, so nothing more goes out for it.
    /// </summary>
    CancelBill = 1,

    /// <summary>
    /// Pay of a different amount from a day on.
    /// </summary>
    ChangePay = 2,

    /// <summary>
    /// An amount more put towards a savings goal each month.
    /// </summary>
    MoreToGoal = 3,

    /// <summary>
    /// An amount more paid off a debt each month.
    /// </summary>
    MoreToDebt = 4,

    /// <summary>
    /// A one-off spend on a day.
    /// </summary>
    OneOffSpend = 5,

    /// <summary>
    /// A new bill, an amount going out regularly from a day on.
    /// </summary>
    NewBill = 6,

    /// <summary>
    /// A loan taken out, the amount borrowed arriving on a day and repaid each month after.
    /// </summary>
    TakeLoan = 7
}
