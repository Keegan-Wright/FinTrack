namespace FinanceTracker.Domain.Forecasting;

/// <summary>
/// A savings goal or debt a what if can put more towards.
/// </summary>
/// <param name="Name">Its name.</param>
/// <param name="AccountId">The account money put towards it goes into, as the user sees it, null when it's not one
/// the forecast follows.</param>
public sealed record WhatIfTarget(string Name, Guid? AccountId);
