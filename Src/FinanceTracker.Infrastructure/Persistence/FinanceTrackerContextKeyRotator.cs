using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common.Encryption;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.Persistence;

/// <summary>
/// Re-encrypts the app's tables under the current key at startup.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Singleton<IEncryptionKeyRotator>]
public sealed class FinanceTrackerContextKeyRotator : ContextEncryptionKeyRotator<FinanceTrackerContext>
{
    /// <param name="dbContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    public FinanceTrackerContextKeyRotator(IDbContextFactory<FinanceTrackerContext> dbContextFactory,
        ILogger<FinanceTrackerContextKeyRotator> logger)
        : base(dbContextFactory, logger)
    {
    }
}
