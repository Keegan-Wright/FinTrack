using FinanceTracker.Ai.Contracts;

namespace FinanceTracker.Tests.Unit.Ai;

public class AiServiceTests : AiServiceTestBase
{
    [Test]
    public async Task GetStatusAsync_NothingTurnedOn_IsOffAndNotOptedIn()
    {
        // Act
        AiStatus status = await Service(AllOff).GetStatusAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(status.AiEnabled).IsFalse();
            await Assert.That(status.McpEnabled).IsFalse();
            await Assert.That(status.ChatEnabled).IsFalse();
            await Assert.That(status.OptedIn).IsFalse();
        }
    }

    [Test]
    public async Task GetStatusAsync_OnlyMcpTurnedOn_SaysSo()
    {
        // Act
        AiStatus status = await Service(McpOnly).GetStatusAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(status.AiEnabled).IsTrue();
            await Assert.That(status.McpEnabled).IsTrue();
            await Assert.That(status.ChatEnabled).IsFalse();
        }
    }

    [Test]
    public async Task ChangeOptInAsync_TurnsItOnForThatUserOnly()
    {
        // Arrange
        Guid other = Guid.NewGuid();

        // Act
        AiStatus status = await Service().ChangeOptInAsync(new ChangeAiOptIn { OptedIn = true }, CancellationToken);

        // Assert
        CurrentUser.UserId = other;
        AiStatus otherStatus = await Service().GetStatusAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(status.OptedIn).IsTrue();
            await Assert.That(otherStatus.OptedIn).IsFalse();
        }
    }

    [Test]
    public async Task ChangeOptInAsync_TurnedOnThenOff_IsOff()
    {
        // Arrange
        await Service().ChangeOptInAsync(new ChangeAiOptIn { OptedIn = true }, CancellationToken);

        // Act
        AiStatus status = await Service().ChangeOptInAsync(new ChangeAiOptIn { OptedIn = false }, CancellationToken);

        // Assert
        await Assert.That(status.OptedIn).IsFalse();
    }
}
