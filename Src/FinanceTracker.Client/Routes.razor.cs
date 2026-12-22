using System.Reflection;
using FinanceTracker.Client.Common.Modules;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;

namespace FinanceTracker.Client;

/// <summary>
/// Routes the client's pages, and the pages of modules built in that the browser loads when first needed.
/// </summary>
public partial class Routes
{
    /// <summary>
    /// Assemblies loaded after the app started, whose pages the router also finds.
    /// </summary>
    private readonly List<Assembly> _lazyLoadedAssemblies = [];

    /// <summary>
    /// Loads the modules built in.
    /// </summary>
    [Inject]
    private IClientModules ClientModules { get; set; } = null!;

    /// <summary>
    /// Loads a module before navigating to one of its pages.
    /// </summary>
    private EventCallback<NavigationContext> OnNavigate => EventCallback.Factory.Create<NavigationContext>(this,
        LoadModuleForAsync);

    /// <summary>
    /// Loads the module whose page <paramref name="context"/> goes to, if it is one.
    /// </summary>
    /// <param name="context">Where the router is going.</param>
    private async Task LoadModuleForAsync(NavigationContext context)
    {
        Assembly? assembly = await ClientModules.LoadForPageAsync(context.Path);

        if (assembly is null)
        {
            return;
        }

        // The router expects a cancelled navigation to throw, or it may render a page it has moved on from
        context.CancellationToken.ThrowIfCancellationRequested();

        if (!_lazyLoadedAssemblies.Contains(assembly))
        {
            _lazyLoadedAssemblies.Add(assembly);
        }
    }
}
