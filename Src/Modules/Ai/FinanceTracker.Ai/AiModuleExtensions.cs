using FinanceTracker.Ai.Backup;
using FinanceTracker.Ai.Chat;
using FinanceTracker.Ai.Contracts;
using FinanceTracker.Ai.Contracts.Chat;
using FinanceTracker.Ai.Contracts.Reviews;
using FinanceTracker.Ai.Mcp;
using FinanceTracker.Ai.Persistence;
using FinanceTracker.Ai.Providers.Ollama;
using FinanceTracker.Ai.Receipts;
using FinanceTracker.Ai.Reviews;
using FinanceTracker.Ai.Services;
using FinanceTracker.Ai.Tools;
using FinanceTracker.Infrastructure.Common.Automation;
using FinanceTracker.Infrastructure.Common.Encryption;
using FinanceTracker.Infrastructure.Common.Exports;
using FinanceTracker.Infrastructure.Common.Tokens;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Quartz;

namespace FinanceTracker.Ai;

/// <summary>
/// Plugs the AI module into the app. Only called by builds made with FinTrackAi=true.
/// </summary>
public static class AiModuleExtensions
{
    extension(WebApplicationBuilder builder)
    {
        /// <summary>
        /// The AI module's services and its tables in <paramref name="connectionString"/>'s database.
        /// </summary>
        /// <param name="connectionString">The app's database.</param>
        public WebApplicationBuilder AddFinTrackAi(string connectionString)
        {
            builder.Services.AddDbContextFactory<FinanceTrackerAiContext>(options =>
                FinanceTrackerAiContextOptions.Configure(options, connectionString));

            builder.Services.TryAddEnumerable(ServiceDescriptor
                .Singleton<IEncryptionKeyRotator, FinanceTrackerAiContextKeyRotator>());

            builder.Services.AddScoped<IAiService, AiService>();
            OllamaSettings ollamaSettings = OllamaSettings.From(builder.Configuration);
            builder.Services.AddSingleton(AiSettings.From(builder.Configuration, ollamaSettings));
            builder.Services.AddOllama(ollamaSettings);
            builder.Services.AddScoped<IAiModelService, AiModelService>();
            builder.Services.AddScoped<IAiModelSettingsService, AiModelSettingsService>();
            builder.Services.AddScoped<IAiConversationService, AiConversationService>();
            builder.Services.AddScoped<IAiChatService, AiChatService>();
            builder.Services.AddScoped<IAiReviewSummaryService, AiReviewSummaryService>();
            builder.Services.AddScoped<IReceiptReader, ReceiptReader>();

            // Quartz merges this with the app's own AddQuartz, the schedules are declared the same way
            builder.Services.AddQuartz(static quartz =>
            {
                quartz.AddJob<ReadReceiptsAsync>(static job =>
                    job.WithIdentity(nameof(ReadReceiptsAsync))
                        .StoreDurably());

                foreach (ScheduledJob job in AiScheduledJobs.All)
                {
                    quartz.AddTrigger(trigger => JobSchedules.Configure(trigger, job.Function, job.Description,
                        job.Expression, job.Retries, job.RetryIntervals));
                }
            });

            builder.Services.AddScoped<IConversationService, ConversationService>();
            builder.Services.AddSingleton<IAnswersInProgress, AnswersInProgress>();

            builder.Services.AddOpenTelemetry()
                .WithTracing(static tracing => tracing.AddSource(AiTelemetry.SourceName))
                .WithMetrics(static metrics => metrics.AddMeter(AiTelemetry.SourceName));

            builder.Services.AddScoped<IBackupSection, AiBackupSection>();

            AiTools tools = new();
            builder.Services.AddSingleton<IAiTools>(tools);
            builder.Services.AddSingleton<PageLinks>();
            builder.Services.AddScoped<IFilterCheck, FilterCheck>();
            builder.Services.AddFinTrackMcp(tools);
            builder.Services.AddSingleton<ITokenScopeCheck, AiTokenScopeCheck>();

            return builder;
        }
    }

    extension(WebApplication app)
    {
        /// <summary>
        /// Applies the AI module's pending migrations, after the app's own. Its tables are re-encrypted with the
        /// app's, by the rotator it registers.
        /// </summary>
        public async Task MigrateAiDatabaseAsync()
        {
            await using AsyncServiceScope scope = app.Services.CreateAsyncScope();

            await using (FinanceTrackerAiContext db = await scope.ServiceProvider

                             .GetRequiredService<IDbContextFactory<FinanceTrackerAiContext>>()
                             .CreateDbContextAsync())
            {
                await db.Database.MigrateAsync();
            }
        }
    }
}
