using FinanceTracker.Ai.Receipts;
using FinanceTracker.Infrastructure.Common;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Ai;

/// <summary>
/// Scopes whose receipt reader is the one a test gives each user, one that reads nothing for anyone else.
/// </summary>
public sealed class FakeUserScopeFactory : IUserScopeFactory, IDisposable
{
    private readonly List<ServiceProvider> _providers = [];

    /// <summary>
    /// Each user's reader.
    /// </summary>
    public Dictionary<Guid, IReceiptReader> Readers { get; } = [];

    public AsyncServiceScope CreateUserScope(Guid userId)
    {
        ServiceCollection services = new();
        services.AddSingleton(Readers.GetValueOrDefault(userId) ?? Substitute.For<IReceiptReader>());
        ServiceProvider provider = services.BuildServiceProvider();
        _providers.Add(provider);

        return provider.CreateAsyncScope();
    }

    public void Dispose()
    {
        foreach (ServiceProvider provider in _providers)
        {
            provider.Dispose();
        }
    }
}
