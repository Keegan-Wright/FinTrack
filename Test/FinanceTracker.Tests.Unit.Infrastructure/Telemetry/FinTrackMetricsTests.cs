using FinanceTracker.Telemetry;
using FinanceTracker.Tests.Unit.Shared;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;

namespace FinanceTracker.Tests.Unit.Infrastructure.Telemetry;

public class FinTrackMetricsTests
{
    [Test]
    public async Task ConnectionSynced_RecordsHowLongInSecondsByOutcome()
    {
        // Arrange
        using TestMetrics metrics = new();
        using MetricCollector<double> durations = metrics.Collect<double>(FinTrackMetrics.ConnectionSyncDurationName);

        // Act
        metrics.Metrics.ConnectionSynced(TimeSpan.FromSeconds(2.5), succeeded: true);
        metrics.Metrics.ConnectionSynced(TimeSpan.FromSeconds(4), succeeded: false);

        // Assert
        IReadOnlyList<CollectedMeasurement<double>> recorded = durations.GetMeasurementSnapshot();

        using (Assert.Multiple())
        {
            await Assert.That(recorded.Select(static x => x.Value)).IsEquivalentTo([2.5, 4]);
            await Assert.That(recorded[0].Tags[TelemetryTags.Outcome]).IsEqualTo("succeeded");
            await Assert.That(recorded[1].Tags[TelemetryTags.Outcome]).IsEqualTo("failed");
        }
    }

    [Test]
    public async Task TransactionsSynced_CountsAddedAndUpdatedApart()
    {
        // Arrange
        using TestMetrics metrics = new();
        using MetricCollector<long> transactions = metrics.Collect<long>(FinTrackMetrics.TransactionsSyncedName);

        // Act
        metrics.Metrics.TransactionsSynced(added: 3, updated: 5);

        // Assert
        Dictionary<string, long> byChange = transactions.GetMeasurementSnapshot()
            .ToDictionary(static x => x.Tags[TelemetryTags.Change]!.ToString()!, static x => x.Value);

        await Assert.That(byChange).IsEquivalentTo(new Dictionary<string, long> { ["added"] = 3, ["updated"] = 5 });
    }

    [Test]
    public async Task NotificationDelivered_TagsTheChannelAndOutcome()
    {
        // Arrange
        using TestMetrics metrics = new();
        using MetricCollector<long> delivered = metrics.Collect<long>(FinTrackMetrics.NotificationsDeliveredName);

        // Act
        metrics.Metrics.NotificationEmailed(succeeded: true);
        metrics.Metrics.NotificationPostedToWebhook(succeeded: false);

        // Assert
        IReadOnlyList<CollectedMeasurement<long>> recorded = delivered.GetMeasurementSnapshot();

        using (Assert.Multiple())
        {
            await Assert.That(recorded[0].Tags[TelemetryTags.NotificationChannel]).IsEqualTo("email");
            await Assert.That(recorded[0].Tags[TelemetryTags.Outcome]).IsEqualTo("succeeded");
            await Assert.That(recorded[1].Tags[TelemetryTags.NotificationChannel]).IsEqualTo("webhook");
            await Assert.That(recorded[1].Tags[TelemetryTags.Outcome]).IsEqualTo("failed");
        }
    }

    [Test]
    public async Task OldestSyncAge_IsWorkedOutWhenCollected()
    {
        // Arrange, found at 08:00 and collected at 11:00 with nothing synced between
        DateTimeOffset syncedAt = new(2026, 11, 10, 8, 0, 0, TimeSpan.Zero);
        using TestMetrics metrics = new(new FixedTimeProvider(syncedAt.UtcDateTime.AddHours(3)));
        using MetricCollector<double> age = metrics.Collect<double>(FinTrackMetrics.OldestSyncAgeName);
        metrics.Metrics.OldestSyncFound(syncedAt);

        // Act
        age.RecordObservableInstruments();

        // Assert, so it keeps climbing if syncing stops rather than holding the last value recorded
        await Assert.That(age.LastMeasurement!.Value).IsEqualTo(TimeSpan.FromHours(3).TotalSeconds);
    }

    [Test]
    public async Task BackupRan_RecordsHowLongInSecondsByOutcome()
    {
        // Arrange
        using TestMetrics metrics = new();
        using MetricCollector<double> durations = metrics.Collect<double>(FinTrackMetrics.BackupDurationName);

        // Act
        metrics.Metrics.BackupRan(TimeSpan.FromSeconds(90), succeeded: true);
        metrics.Metrics.BackupRan(TimeSpan.FromSeconds(3), succeeded: false);

        // Assert
        IReadOnlyList<CollectedMeasurement<double>> recorded = durations.GetMeasurementSnapshot();

        using (Assert.Multiple())
        {
            await Assert.That(recorded.Select(static x => x.Value)).IsEquivalentTo([90.0, 3.0]);
            await Assert.That(recorded[0].Tags[TelemetryTags.Outcome]).IsEqualTo("succeeded");
            await Assert.That(recorded[1].Tags[TelemetryTags.Outcome]).IsEqualTo("failed");
        }
    }

    [Test]
    public async Task NewestBackupFound_AgeWorkedOutWhenCollectedAndSizeRecorded()
    {
        // Arrange, made at 03:00 and collected at 15:00 with none made between
        DateTimeOffset madeAt = new(2026, 12, 11, 3, 0, 0, TimeSpan.Zero);
        using TestMetrics metrics = new(new FixedTimeProvider(madeAt.UtcDateTime.AddHours(12)));
        using MetricCollector<double> age = metrics.Collect<double>(FinTrackMetrics.BackupNewestAgeName);
        using MetricCollector<long> size = metrics.Collect<long>(FinTrackMetrics.BackupNewestSizeName);

        // Act
        metrics.Metrics.NewestBackupFound(madeAt, 2048);
        age.RecordObservableInstruments();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(age.LastMeasurement!.Value).IsEqualTo(TimeSpan.FromHours(12).TotalSeconds);
            await Assert.That(size.LastMeasurement!.Value).IsEqualTo(2048);
        }
    }

    [Test]
    public async Task NewestBackupAge_NoneFound_ReportsNothing()
    {
        // Arrange
        using TestMetrics metrics = new();
        using MetricCollector<double> age = metrics.Collect<double>(FinTrackMetrics.BackupNewestAgeName);

        // Act
        age.RecordObservableInstruments();

        // Assert, nothing while backups are off or before the first, so an alert on its age doesn't fire then
        await Assert.That(age.GetMeasurementSnapshot()).IsEmpty();
    }

    [Test]
    [Arguments(true, 1L)]
    [Arguments(false, 0L)]
    public async Task BackupHealthFound_RecordsOneWhileFailing(bool failing, long expected)
    {
        // Arrange
        using TestMetrics metrics = new();
        using MetricCollector<long> gauge = metrics.Collect<long>(FinTrackMetrics.BackupFailingName);

        // Act
        metrics.Metrics.BackupHealthFound(failing);

        // Assert
        await Assert.That(gauge.LastMeasurement!.Value).IsEqualTo(expected);
    }

    [Test]
    public async Task OldestSyncAge_NothingSynced_ReportsNothing()
    {
        // Arrange
        using TestMetrics metrics = new();
        using MetricCollector<double> age = metrics.Collect<double>(FinTrackMetrics.OldestSyncAgeName);
        metrics.Metrics.OldestSyncFound(null);

        // Act
        age.RecordObservableInstruments();

        // Assert
        await Assert.That(age.GetMeasurementSnapshot()).IsEmpty();
    }

    [Test]
    public async Task TrueLayerThrottled_RecordsTheWaitInSeconds()
    {
        // Arrange
        using TestMetrics metrics = new();
        using MetricCollector<double> waits = metrics.Collect<double>(FinTrackMetrics.TrueLayerThrottleWaitName);

        // Act
        metrics.Metrics.TrueLayerThrottled(TimeSpan.FromMilliseconds(250));

        // Assert
        await Assert.That(waits.LastMeasurement!.Value).IsEqualTo(0.25);
    }

    [Test]
    [Arguments(SingleSignOnFailure.NotStarted, "not_started")]
    [Arguments(SingleSignOnFailure.Provider, "provider")]
    [Arguments(SingleSignOnFailure.NoIdentity, "no_identity")]
    [Arguments(SingleSignOnFailure.NoAccount, "no_account")]
    [Arguments(SingleSignOnFailure.LockedOut, "locked_out")]
    public async Task SingleSignOnFailed_CountsOneTaggedWithWhy(SingleSignOnFailure reason, string tag)
    {
        // Arrange
        using TestMetrics metrics = new();
        using MetricCollector<long> failures = metrics.Collect<long>(FinTrackMetrics.SingleSignOnFailuresName);

        // Act
        metrics.Metrics.SingleSignOnFailed(reason);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(failures.LastMeasurement!.Value).IsEqualTo(1);
            await Assert.That(failures.LastMeasurement.Tags[TelemetryTags.SingleSignOnFailureReason]).IsEqualTo(tag);
        }
    }

    [Test]
    public async Task TransfersMatched_CountsEachDecisionApart()
    {
        // Arrange
        using TestMetrics metrics = new();
        using MetricCollector<long> decisions = metrics.Collect<long>(FinTrackMetrics.TransferDecisionsName);

        // Act
        metrics.Metrics.TransfersMatched(transfers: 4, toReview: 1, cleared: 2);

        // Assert
        await Assert.That(ByTag(decisions, TelemetryTags.TransferDecision)).IsEquivalentTo(
            new Dictionary<string, long> { ["transfer"] = 4, ["to_review"] = 1, ["cleared"] = 2 });
    }

    [Test]
    public async Task BillsSynced_CountsBillsTransactionsAndSuggestionsOnTheirOwnInstruments()
    {
        // Arrange
        using TestMetrics metrics = new();
        using MetricCollector<long> bills = metrics.Collect<long>(FinTrackMetrics.BillChangesName);
        using MetricCollector<long> matched = metrics.Collect<long>(FinTrackMetrics.BillTransactionsMatchedName);
        using MetricCollector<long> suggested = metrics.Collect<long>(FinTrackMetrics.SubscriptionsSuggestedName);

        // Act
        metrics.Metrics.BillsSynced(added: 2, ended: 1, pricesChanged: 3, transactionsMatched: 6,
            subscriptionsSuggested: 1);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(ByTag(bills, TelemetryTags.BillChange)).IsEquivalentTo(
                new Dictionary<string, long> { ["added"] = 2, ["ended"] = 1, ["price_changed"] = 3 });

            await Assert.That(matched.LastMeasurement!.Value).IsEqualTo(6);
            await Assert.That(suggested.LastMeasurement!.Value).IsEqualTo(1);
        }
    }

    [Test]
    public async Task RulesAppliedAndSnapshotsRefreshed_CountWhatChanged()
    {
        // Arrange
        using TestMetrics metrics = new();
        using MetricCollector<long> rules = metrics.Collect<long>(FinTrackMetrics.RulesChangedName);
        using MetricCollector<long> snapshots = metrics.Collect<long>(FinTrackMetrics.SnapshotsRefreshedName);

        // Act
        metrics.Metrics.RulesApplied(transactionsChanged: 5);
        metrics.Metrics.SnapshotsRefreshed(refreshed: 3);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(rules.LastMeasurement!.Value).IsEqualTo(5);
            await Assert.That(snapshots.LastMeasurement!.Value).IsEqualTo(3);
        }
    }

    [Test]
    public async Task Metrics_NeverTagTheUser()
    {
        // Arrange
        using TestMetrics metrics = new();
        using MetricCollector<long> emails = metrics.Collect<long>(FinTrackMetrics.EmailsSentName);
        using MetricCollector<long> raised = metrics.Collect<long>(FinTrackMetrics.NotificationsRaisedName);

        // Act
        metrics.Metrics.EmailSent(succeeded: true);
        metrics.Metrics.NotificationRaised("BillDue");

        // Assert
        IEnumerable<string> tags = emails.GetMeasurementSnapshot().SelectMany(static x => x.Tags.Keys)
            .Concat(raised.GetMeasurementSnapshot().SelectMany(static x => x.Tags.Keys));

        await Assert.That(tags).DoesNotContain(TelemetryTags.UserId);
    }

    private static Dictionary<string, long> ByTag(MetricCollector<long> collector, string tag) =>
        collector.GetMeasurementSnapshot().ToDictionary(x => x.Tags[tag]!.ToString()!, static x => x.Value);
}
