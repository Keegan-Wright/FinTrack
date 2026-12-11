using FinanceTracker.Infrastructure.Common.Encryption;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace FinanceTracker.Tests.Unit.Infrastructure.Persistence.EncryptedContext;

/// <summary>
/// Re-encrypts the test context's tables.
/// </summary>
public sealed class TestEncryptedContextKeyRotator(IDbContextFactory<TestEncryptedContext> dbContextFactory)
    : ContextEncryptionKeyRotator<TestEncryptedContext>(dbContextFactory, NullLogger.Instance);
