using System.Diagnostics;
using FinanceTracker.Infrastructure;
using FinanceTracker.Telemetry;

namespace FinanceTracker.Middleware;

/// <summary>
/// Sets the request's <see cref="CurrentUser"/>, after authentication so the user is known. When someone's signed in,
/// tags the request's span with them and the request's logs too.
/// </summary>
public sealed class CurrentUserMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<CurrentUserMiddleware> _logger;

    /// <param name="next">The rest of the pipeline.</param>
    /// <param name="logger">Starts the user's log scope.</param>
    public CurrentUserMiddleware(RequestDelegate next, ILogger<CurrentUserMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    /// <summary>
    /// Sets the current user and runs the rest of the request in their span and log scope.
    /// </summary>
    /// <param name="context">The request.</param>
    /// <param name="currentUser">The request's current user, set here.</param>
    public async Task InvokeAsync(HttpContext context, CurrentUser currentUser)
    {
        currentUser.Set(context.User);

        if (currentUser.UserIdIfSet is not { } userId)
        {
            await _next(context);

            return;
        }

        Activity.Current?.SetTag(TelemetryTags.UserId, userId.ToString());

        using (_logger.BeginUserScope(userId))
        {
            await _next(context);
        }
    }
}
