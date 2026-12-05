using FinanceTracker.Client.Common.Modules;
using Microsoft.AspNetCore.Components;

namespace FinanceTracker.Client.Components;

/// <summary>
/// Shows the components a module built in puts in one of the app's places, see
/// <see cref="ModuleSlots"/>.
/// </summary>
public partial class ModuleSlot : IDisposable
{
    /// <summary>
    /// Which place this is, one of <see cref="ModuleSlots"/>.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required string Name { get; set; }

    /// <summary>
    /// What the place gives each component, by parameter name, e.g. <see cref="ReviewSlot"/>. Null for none.
    /// </summary>
    [Parameter]
    public IDictionary<string, object>? Parameters { get; set; }

    /// <summary>
    /// Loads the modules built in and finds their components.
    /// </summary>
    [Inject]
    private IClientModules ClientModules { get; set; } = null!;

    /// <summary>
    /// The modules' components for this place, none until they have loaded.
    /// </summary>
    private IReadOnlyList<Type> Components => ClientModules.ComponentsFor(Name);

    /// <inheritdoc/>
    protected override void OnInitialized() => ClientModules.Loaded += OnModuleLoaded;

    /// <inheritdoc/>
    public void Dispose()
    {
        ClientModules.Loaded -= OnModuleLoaded;
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Shows the modules' components once they have loaded.
    /// </summary>
    private void OnModuleLoaded() => _ = InvokeAsync(StateHasChanged);
}
