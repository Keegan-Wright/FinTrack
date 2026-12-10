using Microsoft.Extensions.DependencyInjection;

namespace FinanceTracker.Infrastructure.Common;

/// <summary>
/// Makes scopes whose services act as one user, for modules' work outside a request, e.g. a background service.
/// </summary>
public interface IUserScopeFactory
{
    /// <summary>
    /// A scope whose <see cref="ICurrentUser"/> is <paramref name="userId"/>.
    /// </summary>
    /// <param name="userId">The user.</param>
    AsyncServiceScope CreateUserScope(Guid userId);
}
