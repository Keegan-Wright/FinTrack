#if FINTRACK_AI
using FinanceTracker.Ai.Contracts;
using Microsoft.AspNetCore.Components;

#endif
namespace FinanceTracker.Client.Components.Tokens;

/// <summary>
/// What a new token is for, asked only when there's a choice, which only the AI build with MCP on has.
/// </summary>
public partial class NewTokenDialog
{
#if FINTRACK_AI
    private const string ForApps = "apps";
    private const string ForAiClients = "ai";

    /// <summary>
    /// The user's shared AI status, which says whether AI clients can connect.
    /// </summary>
    [Inject]
    private AiStatusState AiStatusState { get; set; } = null!;

    /// <summary>
    /// What a token can be for, nothing to choose unless AI clients can connect.
    /// </summary>
    private IReadOnlyList<TokenUseOption> UseOptions { get; set; } = [];

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        try
        {
            AiStatus status = await AiStatusState.GetAsync();

            if (status.McpEnabled)
            {
                UseOptions = [new(ForApps, "Apps and scripts"), new(ForAiClients, "AI clients (MCP)")];
            }
        }
        catch (HttpRequestException)
        {
            // Only tokens for apps and scripts can be made until the status can be fetched
        }
    }

    /// <summary>
    /// What this one is for.
    /// </summary>
    private string Use
    {
        get => _model.ForAiClients ? ForAiClients : ForApps;
        set => _model.ForAiClients = value == ForAiClients;
    }

    /// <summary>
    /// Whether changes can be offered, not to AI clients, which only read.
    /// </summary>
    private bool CanOfferChanges => !_model.ForAiClients;

    /// <summary>
    /// The line under the choice.
    /// </summary>
    private string UseHelperText => _model.ForAiClients
        ? "Only AI clients can use it, through MCP, never the API"
        : "Uses the API, AI clients can't use it";
#else
    /// <summary>
    /// What a token can be for, nothing to choose.
    /// </summary>
    private static IReadOnlyList<TokenUseOption> UseOptions { get; } = [];

    /// <summary>
    /// What this one is for, never asked.
    /// </summary>
    private static string Use
    {
        get => string.Empty;
        set => _ = value;
    }

    /// <summary>
    /// Whether changes can be offered, always, as every token is for the API.
    /// </summary>
    private static bool CanOfferChanges => true;

    /// <summary>
    /// The line under the choice, never shown.
    /// </summary>
    private static string UseHelperText => string.Empty;
#endif
}
