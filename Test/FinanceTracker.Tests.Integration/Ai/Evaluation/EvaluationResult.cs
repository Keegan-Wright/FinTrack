#if FINTRACK_AI
using FinanceTracker.Ai.Contracts.Chat;

namespace FinanceTracker.Tests.Integration.Ai.Evaluation;

/// <summary>
/// One answer and how it did.
/// </summary>
public sealed record EvaluationResult(string Model, EvaluationQuestion Question, EvaluationOutcome Outcome,
    AiAnswer Answer);
#endif
