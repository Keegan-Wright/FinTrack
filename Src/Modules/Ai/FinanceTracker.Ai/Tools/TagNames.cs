using FinanceTracker.Contracts.Classifications;
using FinanceTracker.Contracts.Services;

namespace FinanceTracker.Ai.Tools;

/// <summary>
/// The names of the user's own tags, which what they set up points at by id.
/// </summary>
internal static class TagNames
{
    /// <summary>
    /// The names by id.
    /// </summary>
    /// <param name="classificationService">Reads the tags.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<Dictionary<Guid, string>> ReadAsync(IClassificationService classificationService,
        CancellationToken cancellationToken)
    {
        Dictionary<Guid, string> names = [];

        await foreach (Classification tag in classificationService
            .GetAllCustomClassificationsAsync(cancellationToken))
        {
            names[tag.ClassificationId] = tag.Tag ?? string.Empty;
        }

        return names;
    }
}
