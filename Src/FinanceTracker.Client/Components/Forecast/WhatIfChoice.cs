namespace FinanceTracker.Client.Components.Forecast;

/// <summary>
/// A bill, savings goal or debt a what if change can be for.
/// </summary>
/// <param name="Id">Its id.</param>
/// <param name="Name">Its name.</param>
public sealed record WhatIfChoice(Guid Id, string Name);
