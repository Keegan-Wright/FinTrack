using System.Globalization;
using FinanceTracker.Ai.Contracts;

namespace FinanceTracker.Ai.Client;

/// <summary>
/// Models in words.
/// </summary>
internal static class ModelText
{
    private const double BytesInGigabyte = 1_000_000_000;

    /// <summary>
    /// How big a model is, e.g. <c>8.2B parameters, 5.2 GB</c>.
    /// </summary>
    /// <param name="model">The model.</param>
    public static string Size(AiModelSetting model)
    {
        List<string> parts = [];

        if (!string.IsNullOrWhiteSpace(model.ParameterSize))
        {
            parts.Add($"{model.ParameterSize} parameters");
        }

        if (model.SizeInBytes is { } bytes)
        {
            parts.Add(string.Create(CultureInfo.CurrentCulture, $"{bytes / BytesInGigabyte:0.#} GB"));
        }

        return string.Join(", ", parts);
    }
}
