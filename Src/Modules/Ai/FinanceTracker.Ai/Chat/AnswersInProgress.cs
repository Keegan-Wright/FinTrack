using System.Collections.Concurrent;

namespace FinanceTracker.Ai.Chat;

/// <inheritdoc cref="IAnswersInProgress"/>
public sealed class AnswersInProgress : IAnswersInProgress
{
    private readonly ConcurrentDictionary<Guid, byte> _users = new();

    /// <inheritdoc/>
    public IDisposable Start(Guid userId)
    {
        if (!_users.TryAdd(userId, 0))
        {
            throw new AiBusyException();
        }

        return new AnswerInProgress(this, userId);
    }

    /// <summary>
    /// Ends the user's answer.
    /// </summary>
    /// <param name="userId">The user.</param>
    internal void End(Guid userId) => _users.TryRemove(userId, out _);
}
