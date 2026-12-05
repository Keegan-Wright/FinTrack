using System.ComponentModel;

namespace FinanceTracker.Contracts.Forecasting;

/// <summary>
/// When a savings goal is reached as it is and with a what if's changes.
/// </summary>
public class WhatIfGoal
{
    /// <summary>
    /// The goal's id.
    /// </summary>
    [Description("The savings goal's id")]
    public Guid GoalId { get; init; }

    /// <summary>
    /// Its name.
    /// </summary>
    [Description("The savings goal's name")]
    public required string Name { get; init; }

    /// <summary>
    /// When it's reached as it is, null when it never is or already has been.
    /// </summary>
    [Description("When the goal is reached as it is, empty when it never is or already has been")]
    public DateOnly? ReachedBy { get; init; }

    /// <summary>
    /// When it's reached with the changes, null when it never is or already has been.
    /// </summary>
    [Description("When the goal is reached with the changes")]
    public DateOnly? ReachedByAfter { get; init; }

    /// <summary>
    /// Whether it's been reached already.
    /// </summary>
    [Description("Whether the goal has been reached already")]
    public bool Reached { get; init; }
}
