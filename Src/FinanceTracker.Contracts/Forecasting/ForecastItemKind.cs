using System.Text.Json.Serialization;

namespace FinanceTracker.Contracts.Forecasting;

/// <summary>
/// Where money in or out of a forecast comes from.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<ForecastItemKind>))]
public enum ForecastItemKind
{
    /// <summary>
    /// The user's pay, from their pay schedule.
    /// </summary>
    Pay = 1,

    /// <summary>
    /// A bill's expected payment.
    /// </summary>
    Bill = 2,

    /// <summary>
    /// A standing order the bank lists that isn't a bill.
    /// </summary>
    StandingOrder = 3,

    /// <summary>
    /// A direct debit the bank lists that isn't a bill.
    /// </summary>
    DirectDebit = 4,

    /// <summary>
    /// A budget's spending, spread over the days left in its month.
    /// </summary>
    Budget = 5,

    /// <summary>
    /// A payday allocation line moving money out of the account it arrives in.
    /// </summary>
    PaydaySplit = 6,

    /// <summary>
    /// A change tried in a what if, e.g. a one-off spend or more paid to a debt.
    /// </summary>
    WhatIf = 7
}
