using System.Reflection;
using FinanceTracker.Client.Common.Modules;
#if !FINTRACK_WASM_AOT
using Microsoft.AspNetCore.Components.WebAssembly.Services;
#endif

namespace FinanceTracker.Client.Ai;

#if FINTRACK_WASM_AOT
/// <summary>
/// Loads the AI module's browser assembly once, for its pages and the components it shows in the app's slots. Only
/// built with FinTrackAi=true. Compiled ahead of time, the browser already has it, see
/// <see cref="LoadModuleAssemblyAsync"/>.
/// </summary>
public sealed class AiModuleLoader : IClientModules
#else
/// <summary>
/// Loads the AI module's browser assembly once, for its pages and the components it shows in the app's slots. Only
/// built with FinTrackAi=true. On the server, while prerendering, the assembly is already there and loading just finds
/// it.
/// </summary>
/// <param name="lazyAssemblyLoader">Fetches assemblies the browser didn't load at start.</param>
public sealed class AiModuleLoader(LazyAssemblyLoader lazyAssemblyLoader) : IClientModules
#endif
{
    /// <summary>
    /// The module's browser assembly, as the browser fetches it.
    /// </summary>
    private const string AssemblyFile = "FinanceTracker.Ai.Client.wasm";

    /// <summary>
    /// What reads the models' answers, which only the module uses.
    /// </summary>
    private const string MarkdownAssemblyFile = "Markdig.wasm";

    /// <summary>
    /// The address the module's pages live under, without the leading slash.
    /// </summary>
    private const string PagePath = "ai";

    private Task<Assembly>? _loading;

    /// <inheritdoc/>
    public event Action? Loaded;

    /// <summary>
    /// The module's assembly once loaded, null before.
    /// </summary>
    public Assembly? Assembly { get; private set; }

    /// <summary>
    /// Whether <paramref name="path"/> is one of the module's pages.
    /// </summary>
    /// <param name="path">The address being navigated to, without the leading slash, as the router gives it, which can
    /// have a query.</param>
    public static bool IsModulePage(string path)
    {
        string page = path.Split('?', '#')[0];

        return page.Equals(PagePath, StringComparison.OrdinalIgnoreCase) ||
               page.StartsWith($"{PagePath}/", StringComparison.OrdinalIgnoreCase);
    }

    /// <inheritdoc/>
    public IReadOnlyList<Type> ComponentsFor(string slot)
    {
        if (Assembly is null)
        {
            return [];
        }

        return Assembly.GetExportedTypes()
            .Where(type => type.GetCustomAttributes<ModuleSlotAttribute>().Any(x => x.Slot == slot))
            .OrderBy(static type => type.Name, StringComparer.Ordinal)
            .ToList();
    }

    /// <inheritdoc/>
    public Task LoadAsync() => LoadAssemblyAsync();

    /// <inheritdoc/>
    public async Task<Assembly?> LoadForPageAsync(string path)
    {
        if (!IsModulePage(path))
        {
            return null;
        }

        return await LoadAssemblyAsync();
    }

    /// <summary>
    /// Loads the assembly, once however often it's asked for.
    /// </summary>
    private Task<Assembly> LoadAssemblyAsync() => _loading ??= LoadOnceAsync();

    /// <summary>
    /// Fetches and loads the assembly, then tells the slots.
    /// </summary>
    private async Task<Assembly> LoadOnceAsync()
    {
        string name = Path.GetFileNameWithoutExtension(AssemblyFile);
        Assembly = await LoadModuleAssemblyAsync(name);
        Loaded?.Invoke();

        return Assembly;
    }

#if FINTRACK_WASM_AOT
    /// <summary>
    /// The assembly by <paramref name="name"/>. Compiled ahead of time with the app, the runtime fails as it starts if
    /// code it didn't compile is loaded later, so the browser already has it and nothing is fetched.
    /// </summary>
    /// <param name="name">The assembly's name.</param>
    private static Task<Assembly> LoadModuleAssemblyAsync(string name) =>
        Task.FromResult(Assembly.Load(new AssemblyName(name)));
#else
    /// <summary>
    /// Fetches the assembly by <paramref name="name"/>, and what reads Markdown with it, then loads them.
    /// </summary>
    /// <param name="name">The assembly's name.</param>
    private async Task<Assembly> LoadModuleAssemblyAsync(string name)
    {
        IEnumerable<Assembly> loaded = await lazyAssemblyLoader.LoadAssembliesAsync(
            [AssemblyFile, MarkdownAssemblyFile]);

        return loaded.Single(x => x.GetName().Name == name);
    }
#endif
}
