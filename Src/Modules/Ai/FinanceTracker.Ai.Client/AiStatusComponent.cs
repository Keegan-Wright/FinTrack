using FinanceTracker.Ai.Contracts;
using Microsoft.AspNetCore.Components;

namespace FinanceTracker.Ai.Client;

/// <summary>
/// A component that shows only once the user can chat, the install has the chat on and they've turned AI on. Follows
/// them turning it on or off from any page.
/// </summary>
public abstract class AiStatusComponent : ComponentBase, IDisposable
{
    /// <summary>
    /// The user's shared AI status.
    /// </summary>
    [Inject]
    private AiStatusState AiStatusState { get; set; } = null!;

    /// <summary>
    /// Whether the user can chat now.
    /// </summary>
    protected bool CanChat { get; private set; }

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        AiStatusState.Changed += OnStatusChanged;
        await RefreshAsync();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        AiStatusState.Changed -= OnStatusChanged;
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Shows or hides the component for the user's status. A status that can't be fetched hides it.
    /// </summary>
    private async Task RefreshAsync()
    {
        try
        {
            AiStatus status = await AiStatusState.GetAsync();
            CanChat = status is { ChatEnabled: true, OptedIn: true };
        }
        catch (HttpRequestException)
        {
            CanChat = false;
        }
    }

    /// <summary>
    /// Follows the user turning AI on or off.
    /// </summary>
    private void OnStatusChanged() => _ = InvokeAsync(async () =>
    {
        await RefreshAsync();
        StateHasChanged();
    });
}
