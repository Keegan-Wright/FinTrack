using Microsoft.AspNetCore.Components;

namespace FinanceTracker.Client.Common.Components;

/// <summary>
/// Base for a component inside a page that calls services itself, as a page does through
/// <see cref="Pages.PageComponent"/>. A cancellation token tied to the component's lifetime, and the shared state for
/// the loading overlay.
/// </summary>
public class ServiceComponent : ComponentBase, IDisposable
{
    /// <summary>
    /// Cancelled when the component goes.
    /// </summary>
    private readonly CancellationTokenSource _componentCancellationSource = new();

    /// <summary>
    /// Cancelled when the component goes.
    /// </summary>
    protected CancellationToken ComponentCancellation => _componentCancellationSource.Token;

    /// <summary>
    /// The shared UI state, for the loading overlay and the counts in the navigation.
    /// </summary>
    [CascadingParameter]
    protected ApplicationState ApplicationState { get; set; } = null!;

    /// <summary>
    /// Cancels outstanding work.
    /// </summary>
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Cancels outstanding work. Cancelled, not disposed, as with <see cref="Pages.PageComponent"/>, work still
    /// running reads the token once it resumes, and a disposed source throws there.
    /// </summary>
    /// <param name="disposing">Whether it's called from <see cref="Dispose()"/>.</param>
    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            _componentCancellationSource.Cancel();
        }
    }
}
