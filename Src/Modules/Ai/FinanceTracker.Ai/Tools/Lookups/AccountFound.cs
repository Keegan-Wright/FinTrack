namespace FinanceTracker.Ai.Tools.Lookups;

/// <summary>
/// One of the user's accounts, to choose from.
/// </summary>
/// <param name="Id">Its id, for the other tools' account filters.</param>
/// <param name="Name">Its name. Accounts can share one.</param>
/// <param name="Bank">The bank it's with.</param>
public sealed record AccountFound(Guid Id, string Name, string Bank);
