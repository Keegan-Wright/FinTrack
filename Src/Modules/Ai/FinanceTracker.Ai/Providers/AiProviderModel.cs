namespace FinanceTracker.Ai.Providers;

/// <summary>
/// A model a provider has.
/// </summary>
/// <param name="Name">Its name, e.g. <c>qwen3:8b</c>.</param>
/// <param name="ParameterSize">How many parameters it has, e.g. <c>8.2B</c>, null when the provider doesn't
/// say.</param>
/// <param name="SizeInBytes">How many bytes it takes up.</param>
public sealed record AiProviderModel(string Name, string? ParameterSize, long SizeInBytes);
