#if FINTRACK_AI
namespace FinanceTracker.Tests.Integration.Ai.Evaluation;

/// <summary>
/// One way an answer can be right. It has every amount and matches every pattern.
/// </summary>
/// <param name="Amounts">Amounts the answer has to have.</param>
/// <param name="Patterns">Patterns it has to match, ignoring case.</param>
public sealed record EvaluationExpectation(decimal[] Amounts, string[] Patterns);
#endif
