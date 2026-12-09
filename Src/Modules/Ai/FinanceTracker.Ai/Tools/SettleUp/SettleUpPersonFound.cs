namespace FinanceTracker.Ai.Tools.SettleUp;

/// <summary>
/// What's owed between the user and one person.
/// </summary>
/// <param name="Name">Their name.</param>
/// <param name="TheyOweYou">What they owe the user, below 0 when the user owes them.</param>
/// <param name="IsLinked">Whether they're a linked user who sees the same balance from their side.</param>
/// <param name="PaymentsToCheck">How many payments may have settled up, waiting for the user to count or dismiss.
/// </param>
/// <param name="Recent">What happened lately between them, newest first, at most
/// <see cref="SettleUpTools.MostEntries"/>.</param>
public sealed record SettleUpPersonFound(string Name, decimal TheyOweYou, bool IsLinked, int PaymentsToCheck,
    List<SettleUpEntryFound> Recent);
