using FinanceTracker.Ai.Contracts;
using FinanceTracker.Client.Common.Modules;
using MudBlazor;

namespace FinanceTracker.Client.Ai;

/// <summary>
/// Offers to ask the AI about what's typed into search, once the user can chat. Opens the chat with the question
/// typed in, for them to send.
/// </summary>
public sealed class AskAiSearchAction : ISearchAction
{
    private readonly AiStatusState _aiStatusState;

    /// <param name="aiStatusState">Says whether the user can chat.</param>
    public AskAiSearchAction(AiStatusState aiStatusState) => _aiStatusState = aiStatusState;

    /// <inheritdoc/>
    public string Icon => Icons.Material.Outlined.AutoAwesome;

    /// <inheritdoc/>
    public async Task<bool> IsAvailableAsync()
    {
        try
        {
            AiStatus status = await _aiStatusState.GetAsync();

            return status is { ChatEnabled: true, OptedIn: true };
        }
        catch (HttpRequestException)
        {
            return false;
        }
    }

    /// <inheritdoc/>
    public string LabelFor(string query) => $"Ask AI about \"{query}\"";

    /// <inheritdoc/>
    public string HrefFor(string query) => $"Ai?ask={Uri.EscapeDataString(query)}";
}
