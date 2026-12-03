using Microsoft.AspNetCore.Components;

namespace FinanceTracker.Client.State;

/// <summary>
/// Registers <see cref="PageStateSerializer{T}"/>, on the server for the prerender and in the browser.
/// </summary>
public static class PageStateServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Has every page's <c>[PersistentState]</c> values written and read with generated code.
        /// </summary>
        public IServiceCollection AddPageStateJson() =>
            services.AddSingleton(typeof(PersistentComponentStateSerializer<>), typeof(PageStateSerializer<>));
    }
}
