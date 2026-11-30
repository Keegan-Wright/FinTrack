namespace FinanceTracker.Ai.Chat;

/// <summary>
/// An answer on its way, ended by disposing it.
/// </summary>
/// <param name="answers">Where it's counted.</param>
/// <param name="userId">Whose it is.</param>
internal sealed class AnswerInProgress(AnswersInProgress answers, Guid userId) : IDisposable
{
    private bool _ended;

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_ended)
        {
            return;
        }

        _ended = true;
        answers.End(userId);
    }
}
