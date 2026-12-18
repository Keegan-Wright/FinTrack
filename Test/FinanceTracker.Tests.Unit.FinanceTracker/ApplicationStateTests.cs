using System.ComponentModel;
using FinanceTracker.Client;
using FinanceTracker.Client.Common;
using FinanceTracker.Contracts.OpenBanking;

namespace FinanceTracker.Tests.Unit.FinanceTracker;

public class ApplicationStateTests
{
    [Test]
    public async Task Loading_Changed_RaisesPropertyChanged()
    {
        // Arrange
        var subject = new ApplicationState();
        List<string> changed = [];
        subject.PropertyChanged += (_, args) => changed.Add(args.PropertyName ?? string.Empty);

        // Act
        subject.Loading = true;

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(subject.Loading).IsTrue();
            await Assert.That(changed).IsEquivalentTo([nameof(ApplicationState.Loading)]);
        }
    }

    [Test]
    public async Task CountConnectionsToRenew_LeavesOutPausedBanks()
    {
        // Arrange
        var subject = new ApplicationState();

        // Act
        subject.CountConnectionsToRenew([
            Connection(ConsentState.RenewSoon, paused: false),
            Connection(ConsentState.Lapsed, paused: true),
            Connection(ConsentState.Active, paused: false)
        ]);

        // Assert
        await Assert.That(subject.ConnectionsToRenew).IsEqualTo(1);
    }

    [Test]
    public async Task LoadingMessage_Changed_RaisesPropertyChanged()
    {
        // Arrange
        var subject = new ApplicationState();
        List<string> changed = [];
        subject.PropertyChanged += (_, args) => changed.Add(args.PropertyName ?? string.Empty);

        // Act
        subject.LoadingMessage = "Syncing";

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(subject.LoadingMessage).IsEqualTo("Syncing");
            await Assert.That(changed).IsEquivalentTo([nameof(ApplicationState.LoadingMessage)]);
        }
    }

    [Test]
    public async Task SettingSameValue_DoesNotRaisePropertyChanged()
    {
        // Arrange
        var subject = new ApplicationState { Loading = true, LoadingMessage = "Syncing" };
        List<string> changed = [];
        subject.PropertyChanged += (_, args) => changed.Add(args.PropertyName ?? string.Empty);

        // Act
        subject.Loading = true;
        subject.LoadingMessage = "Syncing";

        // Assert
        await Assert.That(changed.Count).IsEqualTo(0);
    }

    [Test]
    public async Task PropertyChanged_WithoutSubscribers_DoesNotThrow()
    {
        var subject = new ApplicationState();

        subject.Loading = true;
        subject.LoadingMessage = null;

        await Assert.That(subject.Loading).IsTrue();
    }

    [Test]
    public async Task ApplicationState_IsNotifyPropertyChanged()
    {
        await Assert.That(new ApplicationState()).IsAssignableTo<INotifyPropertyChanged>();
    }

    private static BankConnectionSummary Connection(ConsentState state, bool paused) => new()
    {
        ConnectionId = Guid.NewGuid(),
        Name = "Bank",
        Logo = [],
        ConsentExpiresAt = DateTime.UtcNow,
        ConsentState = state,
        SyncPaused = paused
    };
}
