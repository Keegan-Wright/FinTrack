using FinanceTracker.Ai.Providers;

namespace FinanceTracker.Ai.Chat;

/// <summary>
/// The model giving an answer.
/// </summary>
/// <param name="Provider">What it runs on.</param>
/// <param name="Name">Its name.</param>
public sealed record AnsweringModel(AiProviderKind Provider, string Name);
