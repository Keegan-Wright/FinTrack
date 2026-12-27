using System.Security.Claims;

namespace FinanceTracker.Tokens;

/// <summary>
/// Logs which token made a change, as the change's own log only says whose it was. Changes made signed in to the app
/// aren't logged here.
/// </summary>
internal sealed class TokenChangeFilter : IEndpointFilter
{
    private readonly ILogger<TokenChangeFilter> _logger;

    /// <param name="logger">Its logger.</param>
    public TokenChangeFilter(ILogger<TokenChangeFilter> logger) => _logger = logger;

    /// <inheritdoc/>
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context,
        EndpointFilterDelegate next)
    {
        // A change that's refused throws, so only ones made are logged
        object? result = await next(context);
        HttpContext http = context.HttpContext;
        string? tokenId = http.User.FindFirst(PersonalAccessTokenDefaults.TokenIdClaim)?.Value;

        if (tokenId is not null)
        {
            string userId = http.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? string.Empty;
            string route = (http.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? string.Empty;
            _logger.LogTokenChange(userId, tokenId, http.Request.Method, route);
        }

        return result;
    }
}
