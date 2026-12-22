using FinanceTracker.Ai.Persistence;
using FinanceTracker.Infrastructure.Common.Tokens;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Ai.Mcp;

/// <summary>
/// Lets an AI client's token sign in only while MCP is on for the install and its user has AI turned on, so turning
/// it off on Your profile cuts off their AI clients too.
/// </summary>
/// <param name="contextFactory">Reads whether the user has turned AI on.</param>
/// <param name="aiSettings">Says whether MCP is on.</param>
public sealed class AiTokenScopeCheck(IDbContextFactory<FinanceTrackerAiContext> contextFactory,
    AiSettings aiSettings) : ITokenScopeCheck
{
    /// <summary>
    /// The core's name for the AI clients' scope.
    /// </summary>
    public string Scope => "Ai";

    /// <inheritdoc/>
    public async Task<bool> AllowsAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (!aiSettings.McpEnabled)
        {
            return false;
        }

        await using FinanceTrackerAiContext context = await contextFactory.CreateDbContextAsync(cancellationToken);

        return await context.UserSettings.AnyAsync(x => x.UserId == userId && x.OptedIn, cancellationToken);
    }
}
