using FinanceTracker.Ai;
using FinanceTracker.Ai.Chat;
using FinanceTracker.Ai.Contracts;
using FinanceTracker.Ai.Contracts.Chat;
using FinanceTracker.Ai.Persistence;
using FinanceTracker.Ai.Services;
using FinanceTracker.Ai.Tools;
using FinanceTracker.Contracts.Debts;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Infrastructure.Common.Accounts;
using FinanceTracker.Tests.Unit.Shared;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Ai;

/// <summary>
/// Asks questions of a model that streams what a test hands it, as a user with AI on and a model to use.
/// </summary>
public abstract class AiChatTestBase : AiServiceTestBase
{
    protected const string Model = "qwen3:8b";
    protected const string OtherModel = "qwen3:4b";
    protected static readonly DateTime Now = new(2026, 6, 15, 12, 0, 0, DateTimeKind.Utc);

    private readonly FixedTimeProvider _time = new(Now, TimeZoneInfo.Utc);

    protected FakeAiProvider Provider { get; } = new();

    protected IAnswersInProgress AnswersInProgress { get; } = new AnswersInProgress();

    /// <summary>
    /// Where the chat logs.
    /// </summary>
    protected ILogger<AiChatService> Logger { get; set; } = NullLogger<AiChatService>.Instance;

    [Before(Test)]
    public async Task TurnOnAsync()
    {
        Provider.Install(Model);
        Provider.Install(OtherModel);
        await using FinanceTrackerAiContext context = ContextFactory.CreateDbContext();
        context.AllowedModels.Add(new AiAllowedModel { Name = Model, IsDefault = true });
        context.AllowedModels.Add(new AiAllowedModel { Name = OtherModel });
        context.UserSettings.Add(new AiUserSetting { UserId = CurrentUser.UserId, OptedIn = true });
        await context.SaveChangesAsync(CancellationToken);
    }

    protected AiConversationService Conversations() => new(CurrentUser, ContextFactory);

    protected IAiService Ai() => Service(Settings);

    /// <summary>
    /// What's turned on, everything unless a test says otherwise.
    /// </summary>
    protected AiSettings Settings { get; set; } = AllOn;

    /// <summary>
    /// The chat, with a car loan for the tools to find.
    /// </summary>
    protected AiChatService Chat()
    {
        IDebtsService debts = Substitute.For<IDebtsService>();

        debts.GetDebtsAsync(Arg.Any<CancellationToken>()).Returns(_ =>
            new[] { new Debt { Name = "Car loan", Owed = 4200m, Forecast = new DebtForecast() } }.ToAsyncEnumerable());

        ServiceCollection services = new();
        services.AddSingleton(debts);
        services.AddSingleton(Substitute.For<IAccountReader>());
        services.AddSingleton<TimeProvider>(_time);

        services.AddSingleton<IConfiguration>(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [PageLinks.PublicUrlVariable] = "https://fintrack.example.test"
            })
            .Build());

        services.AddSingleton<PageLinks>();

        return new AiChatService(CurrentUser, Ai(), new AiModelService(CurrentUser, ContextFactory, Provider),
            new ConversationService(CurrentUser, ContextFactory, _time), Provider, new AiTools(), AnswersInProgress,
            services.BuildServiceProvider(), _time, Logger);
    }

    /// <summary>
    /// Asks a question, with the model streaming <paramref name="rounds"/>.
    /// </summary>
    protected async Task<List<AiChatUpdate>> AskAsync(AskAi ask, params object[][] rounds)
    {
        Provider.Client = new StreamingChatClient(rounds);

        return await Chat().AskAsync(ask, CancellationToken).ToListAsync(CancellationToken);
    }

    /// <summary>
    /// The only conversation, in full.
    /// </summary>
    protected async Task<AiConversation> OnlyConversationAsync()
    {
        AiConversationSummary summary = (await Conversations().GetConversationsAsync(CancellationToken)).Single();

        return (await Conversations().GetConversationAsync(summary.Id, CancellationToken))!;
    }
}
