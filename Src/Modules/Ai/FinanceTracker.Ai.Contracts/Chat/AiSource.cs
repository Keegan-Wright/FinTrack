namespace FinanceTracker.Ai.Contracts.Chat;

/// <summary>
/// Something an answer was worked out from, with the page it can be checked on and the data it gave.
/// </summary>
/// <param name="Name">What it is, e.g. <c>Transactions</c>.</param>
/// <param name="Path">The FinTrack page's path, e.g. <c>/Transactions</c>.</param>
/// <param name="Details">What was asked for, e.g. <c>Eating out, all dates</c>, null when nothing narrows it.</param>
/// <param name="Data">The data the model was given.</param>
/// <param name="FoundNothing">Whether nothing matched what was asked for, so zeros in it aren't an answer.</param>
/// <param name="OpenLabel">What a button opening <paramref name="Path"/> says, for a page the user is meant to go
/// on to, e.g. a drafted rule to check and save. Null for one that's only there to check the answer against.</param>
public sealed record AiSource(string Name, string Path, string? Details, AiSourceData Data,
    bool FoundNothing, string? OpenLabel = null);
