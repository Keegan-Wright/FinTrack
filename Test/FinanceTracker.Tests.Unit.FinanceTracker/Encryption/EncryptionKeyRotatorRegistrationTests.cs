using FinanceTracker.Infrastructure.Common.Encryption;
using FinanceTracker.Infrastructure.Documents;
using FinanceTracker.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace FinanceTracker.Tests.Unit.FinanceTracker.Encryption;

public class EncryptionKeyRotatorRegistrationTests
{
    [Test]
    public async Task AddFinanceTrackerServices_RegistersEveryRotatorTheAppRuns()
    {
        // Arrange
        ServiceCollection services = [];

        // Act
        Program.AddFinanceTrackerServices(services);

        List<Type> rotators = services
            .Where(static x => x.ServiceType == typeof(IEncryptionKeyRotator))
            .Select(static x => x.ImplementationType!)
            .ToList();

        // Assert
        await Assert.That(rotators)
            .IsEquivalentTo([typeof(FinanceTrackerContextKeyRotator), typeof(DocumentFileKeyRotator)]);
    }
}
