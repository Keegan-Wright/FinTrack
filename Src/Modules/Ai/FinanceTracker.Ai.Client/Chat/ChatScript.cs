using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace FinanceTracker.Ai.Client.Chat;

/// <summary>
/// The chat's script. Only conveniences, the chat works without them, so a script that fails or a page that's gone
/// changes nothing.
/// </summary>
/// <param name="jsRuntime">Loads and calls it.</param>
public sealed class ChatScript(IJSRuntime jsRuntime) : IAsyncDisposable
{
    /// <summary>
    /// Where it's served.
    /// </summary>
    private const string Path = "./_content/FinanceTracker.Ai.Client/chat.js";

    private IJSObjectReference? _script;

    /// <summary>
    /// Loads it.
    /// </summary>
    public async Task LoadAsync()
    {
        try
        {
            _script = await jsRuntime.InvokeAsync<IJSObjectReference>("import", Path);
        }
        catch (JSException)
        {
            // The chat works without it
        }
    }

    /// <summary>
    /// Has Enter send a question, where there's a keyboard.
    /// </summary>
    /// <param name="composer">Where the question is typed.</param>
    public Task SendOnEnterAsync(ElementReference composer) => CallAsync("sendOnEnter", composer);

    /// <summary>
    /// Scrolls to the end of the page.
    /// </summary>
    public Task GoToEndAsync() => CallAsync("goToEnd");

    /// <summary>
    /// Whether the user is at the end of the page, rather than reading further up.
    /// </summary>
    public async Task<bool> IsAtEndAsync()
    {
        if (_script is null)
        {
            return false;
        }

        try
        {
            return await _script.InvokeAsync<bool>("isAtEnd");
        }
        catch (JSException)
        {
            return false;
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        try
        {
            if (_script is not null)
            {
                await _script.DisposeAsync();
            }
        }
        catch (JSDisconnectedException)
        {
            // The page has gone, and the script with it
        }
    }

    /// <summary>
    /// Calls one of its functions.
    /// </summary>
    /// <param name="function">The function.</param>
    /// <param name="arguments">What it's given.</param>
    private async Task CallAsync(string function, params object?[] arguments)
    {
        if (_script is null)
        {
            return;
        }

        try
        {
            await _script.InvokeVoidAsync(function, arguments);
        }
        catch (JSException)
        {
            // The chat works without it
        }
    }
}
