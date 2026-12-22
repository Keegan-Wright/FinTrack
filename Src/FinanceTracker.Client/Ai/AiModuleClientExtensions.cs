using FinanceTracker.Ai.Contracts;
using FinanceTracker.Ai.Contracts.Chat;
using FinanceTracker.Ai.Contracts.Reviews;
using FinanceTracker.Client.Common.Modules;

namespace FinanceTracker.Client.Ai;

/// <summary>
/// Plugs the AI module into the browser app.
/// </summary>
public static class AiModuleClientExtensions
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// What loads the module and what its components inject. One of each per browser tab.
        /// </summary>
        public IServiceCollection AddFinTrackAiModule()
        {
            services.AddSingleton<IClientModules, AiModuleLoader>();
            services.AddSingleton<IAiService, AiApiClient>();
            services.AddSingleton<IAiModelService, AiModelApiClient>();
            services.AddSingleton<IAiModelSettingsService, AiModelSettingsApiClient>();
            services.AddSingleton<IAiConversationService, AiConversationApiClient>();
            services.AddSingleton<IAiChatService, AiChatApiClient>();
            services.AddSingleton<IAiReviewSummaryService, AiReviewSummaryApiClient>();
            services.AddSingleton<AiStatusState>();
            services.AddSingleton<ISearchAction, AskAiSearchAction>();

            return services;
        }
    }
}
