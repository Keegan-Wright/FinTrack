using System.ComponentModel;

namespace FinanceTracker.Contracts.Forecasting;

/// <summary>
/// When a debt is paid off as it is and with a what if's changes.
/// </summary>
public class WhatIfDebt
{
    /// <summary>
    /// The debt's id.
    /// </summary>
    [Description("The debt's id")]
    public Guid DebtId { get; init; }

    /// <summary>
    /// Its name.
    /// </summary>
    [Description("The debt's name")]
    public required string Name { get; init; }

    /// <summary>
    /// When it's paid off as it is, null when the payment never clears it.
    /// </summary>
    [Description("When the debt is paid off as it is, empty when it never is")]
    public DateOnly? PaidOffOn { get; init; }

    /// <summary>
    /// When it's paid off with the changes, null when the payment never clears it.
    /// </summary>
    [Description("When the debt is paid off with the changes, empty when it never is")]
    public DateOnly? PaidOffOnAfter { get; init; }

    /// <summary>
    /// The interest still to pay as it is, null when it's never paid off.
    /// </summary>
    [Description("The interest still to pay as it is")]
    public decimal? Interest { get; init; }

    /// <summary>
    /// The interest still to pay with the changes, null when it's never paid off.
    /// </summary>
    [Description("The interest still to pay with the changes")]
    public decimal? InterestAfter { get; init; }

    /// <summary>
    /// Whether it's a loan the what if takes out, so there's nothing to compare it with.
    /// </summary>
    [Description("Whether it's a loan the what if takes out")]
    public bool IsNew { get; init; }
}
