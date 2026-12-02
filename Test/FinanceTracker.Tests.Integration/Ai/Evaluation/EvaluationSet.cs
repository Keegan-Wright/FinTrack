namespace FinanceTracker.Tests.Integration.Ai.Evaluation;

/// <summary>
/// Which questions a question is one of, so a change made for some can't be taken for an improvement to all.
/// </summary>
public enum EvaluationSet
{
    /// <summary>
    /// The first questions, kept as they were to compare with earlier runs.
    /// </summary>
    First,

    /// <summary>
    /// Later questions.
    /// </summary>
    Later,

    /// <summary>
    /// Questions no tool or prompt is ever changed for. Only for seeing whether a change helps in general.
    /// </summary>
    HeldOut
}
