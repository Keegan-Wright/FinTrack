namespace FinanceTracker.Ai.Contracts;

/// <summary>
/// A model on the AI server, for an admin choosing which users may use.
/// </summary>
public sealed class AiModelSetting
{
    /// <summary>
    /// The model's name, e.g. <c>qwen3:8b</c>.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// How many parameters it has, e.g. <c>8.2B</c>, null when its provider doesn't say.
    /// </summary>
    public string? ParameterSize { get; init; }

    /// <summary>
    /// How many bytes it takes up, null when it isn't installed.
    /// </summary>
    public long? SizeInBytes { get; init; }

    /// <summary>
    /// Whether it's on the AI server. One allowed earlier may have been removed since.
    /// </summary>
    public bool Installed { get; init; }

    /// <summary>
    /// Whether it can call tools. One that can't has no way to read the user's data, so it can't be allowed.
    /// </summary>
    public bool CanUseTools { get; init; }

    /// <summary>
    /// Whether users may use it.
    /// </summary>
    public bool Allowed { get; init; }

    /// <summary>
    /// Whether it's the default for anyone who hasn't chosen one.
    /// </summary>
    public bool IsDefault { get; init; }
}
