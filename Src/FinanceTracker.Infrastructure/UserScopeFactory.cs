using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using Microsoft.Extensions.DependencyInjection;

namespace FinanceTracker.Infrastructure;

/// <inheritdoc cref="IUserScopeFactory"/>
/// <param name="serviceScopeFactory">Makes the scopes.</param>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Singleton<IUserScopeFactory>]
public sealed class UserScopeFactory(IServiceScopeFactory serviceScopeFactory) : IUserScopeFactory
{
    /// <inheritdoc/>
    public AsyncServiceScope CreateUserScope(Guid userId) => serviceScopeFactory.CreateUserScope(userId);
}
