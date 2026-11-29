using FinanceTracker.Ai.Contracts.Chat;

namespace FinanceTracker.Ai.Backup;

/// <summary>
/// The user's AI data in their backup.
/// </summary>
/// <param name="OptedIn">Whether they've turned AI on for themselves.</param>
/// <param name="Model">The model they chose, null for the install's default.</param>
/// <param name="Conversations">Their conversations, latest first.</param>
public sealed record AiBackup(bool OptedIn, string? Model, IReadOnlyList<AiConversation> Conversations);
