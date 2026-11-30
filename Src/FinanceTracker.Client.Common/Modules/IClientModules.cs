using System.Reflection;

namespace FinanceTracker.Client.Common.Modules;

/// <summary>
/// The modules built into the app, whose pages and components load after it has started.
/// </summary>
public interface IClientModules
{
    /// <summary>
    /// Raised once the modules have loaded, so the slots can show their components.
    /// </summary>
    event Action? Loaded;

    /// <summary>
    /// The modules' components for <paramref name="slot"/>, none before they have loaded.
    /// </summary>
    /// <param name="slot">The place in the app, one of <see cref="ModuleSlots"/>.</param>
    IReadOnlyList<Type> ComponentsFor(string slot);

    /// <summary>
    /// Loads the modules, once however often it's asked for.
    /// </summary>
    Task LoadAsync();

    /// <summary>
    /// Loads the module <paramref name="path"/> is a page of. Null when it isn't a module's page.
    /// </summary>
    /// <param name="path">The address being opened, without the leading slash. It can have a query.</param>
    Task<Assembly?> LoadForPageAsync(string path);
}
