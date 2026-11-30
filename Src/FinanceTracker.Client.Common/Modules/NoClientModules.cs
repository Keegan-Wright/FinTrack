using System.Reflection;

namespace FinanceTracker.Client.Common.Modules;

/// <summary>
/// The plain build, which has no modules.
/// </summary>
public sealed class NoClientModules : IClientModules
{
    /// <inheritdoc/>
    public event Action? Loaded
    {
        // Nothing loads, so it's never raised
        add { }
        remove { }
    }

    /// <inheritdoc/>
    public IReadOnlyList<Type> ComponentsFor(string slot) => [];

    /// <inheritdoc/>
    public Task LoadAsync() => Task.CompletedTask;

    /// <inheritdoc/>
    public Task<Assembly?> LoadForPageAsync(string path) => Task.FromResult<Assembly?>(null);
}
