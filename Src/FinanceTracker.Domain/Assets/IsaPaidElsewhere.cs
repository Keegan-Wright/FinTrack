namespace FinanceTracker.Domain.Assets;

/// <summary>
/// What the user says they paid into an ISA asset in a tax year from somewhere FinTrack doesn't see, e.g. an
/// account that isn't connected. It's added to what linked transactions and payday lines paid in.
/// </summary>
/// <param name="StartYear">The year the tax year starts in.</param>
/// <param name="Amount">What was paid in, more than 0.</param>
public sealed record IsaPaidElsewhere(int StartYear, decimal Amount);
