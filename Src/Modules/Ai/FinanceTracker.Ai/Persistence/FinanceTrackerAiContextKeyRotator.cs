using FinanceTracker.Infrastructure.Common.Encryption;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Ai.Persistence;

/// <summary>
/// Re-encrypts the AI module's tables under the current key at startup, with the app's.
/// </summary>
public sealed class FinanceTrackerAiContextKeyRotator : ContextEncryptionKeyRotator<FinanceTrackerAiContext>
{
    /// <param name="dbContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    public FinanceTrackerAiContextKeyRotator(IDbContextFactory<FinanceTrackerAiContext> dbContextFactory,
        ILogger<FinanceTrackerAiContextKeyRotator> logger)
        : base(dbContextFactory, logger)
    {
    }
}
