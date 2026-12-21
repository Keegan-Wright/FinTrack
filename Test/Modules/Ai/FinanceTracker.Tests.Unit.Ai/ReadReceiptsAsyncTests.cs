using FinanceTracker.Ai;
using FinanceTracker.Ai.Persistence;
using FinanceTracker.Ai.Providers;
using FinanceTracker.Ai.Receipts;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Quartz;

namespace FinanceTracker.Tests.Unit.Ai;

/// <summary>
/// Goes through the users with AI turned on, reading their receipts as them.
/// </summary>
[Category("AiModule")]
public class ReadReceiptsAsyncTests : AiServiceTestBase
{
    private readonly Guid _sam = Guid.NewGuid();
    private readonly Guid _jo = Guid.NewGuid();
    private readonly Guid _alex = Guid.NewGuid();
    private readonly FakeUserScopeFactory _userScopes = new();

    [Before(Test)]
    public async Task SeedAsync()
    {
        await using FinanceTrackerAiContext context = ContextFactory.CreateDbContext();
        context.UserSettings.Add(new AiUserSetting { UserId = _sam, OptedIn = true });
        context.UserSettings.Add(new AiUserSetting { UserId = _jo, OptedIn = true });
        context.UserSettings.Add(new AiUserSetting { UserId = _alex, OptedIn = false });
        await context.SaveChangesAsync(CancellationToken);

        foreach (Guid userId in new[] { _sam, _jo, _alex })
        {
            _userScopes.Readers[userId] = Substitute.For<IReceiptReader>();
        }
    }

    [After(Test)]
    public void TearDown() => _userScopes.Dispose();

    [Test]
    public async Task ReadAll_ReadsEachUserWithAiOn()
    {
        // Act
        await Subject().ReadAllAsync(CancellationToken);

        // Assert
        await _userScopes.Readers[_sam].Received(1).ReadUnreadAsync(Arg.Any<CancellationToken>());
        await _userScopes.Readers[_jo].Received(1).ReadUnreadAsync(Arg.Any<CancellationToken>());
        await _userScopes.Readers[_alex].DidNotReceive().ReadUnreadAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task ReadAll_AiServerDown_StopsUntilNextTime()
    {
        // Arrange
        foreach (IReceiptReader reader in _userScopes.Readers.Values)
        {
            reader.ReadUnreadAsync(Arg.Any<CancellationToken>())
                .ThrowsAsync(new AiProviderUnavailableException("Down"));
        }

        // Act
        await Subject().ReadAllAsync(CancellationToken);

        // Assert, whichever user came first, nobody after them was tried
        int tried = _userScopes.Readers.Values.Count(static x => x.ReceivedCalls().Any());
        await Assert.That(tried).IsEqualTo(1);
    }

    [Test]
    public async Task ReadAll_OneUserFails_TheOthersAreStillRead()
    {
        // Arrange
        _userScopes.Readers[_sam].ReadUnreadAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new IOException("The file's gone"));

        _userScopes.Readers[_jo].ReadUnreadAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new IOException("The file's gone"));

        // Act
        await Subject().ReadAllAsync(CancellationToken);

        // Assert
        await _userScopes.Readers[_sam].Received(1).ReadUnreadAsync(Arg.Any<CancellationToken>());
        await _userScopes.Readers[_jo].Received(1).ReadUnreadAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Execute_ChatOff_ReadsNobody()
    {
        // Act
        await Subject(new AiSettings(AiEnabled: true, McpEnabled: true, ChatEnabled: false))
            .Execute(Substitute.For<IJobExecutionContext>(), CancellationToken);

        // Assert
        await Assert.That(_userScopes.Readers.Values.Any(static x => x.ReceivedCalls().Any())).IsFalse();
    }

    private ReadReceiptsAsync Subject() => Subject(AllOn);

    private ReadReceiptsAsync Subject(AiSettings aiSettings) =>
        new(aiSettings, ContextFactory, _userScopes, NullLogger<ReadReceiptsAsync>.Instance);
}
