using FinanceTracker.Infrastructure.Backups;
using FinanceTracker.Telemetry;
using FinanceTracker.Tests.Unit.Shared;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Backups;

public class BackupHealthServiceTests : InfrastructureTestBase
{
    private const string Backup = "fintrack-backup-20261213-030000.zip";

    private static readonly DateTime Monday = new(2026, 12, 14, 3, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Tuesday = Monday.AddDays(1);

    private readonly IBackupAdminNotices _notices = Substitute.For<IBackupAdminNotices>();
    private readonly IBackupFolder _backupFolder = Substitute.For<IBackupFolder>();
    private readonly TestMetrics _metrics = new();

    [Test]
    public async Task GetAsync_NothingRecorded_IsNull()
    {
        // Act & Assert
        await Assert.That(await CreateSubject(Monday).GetAsync(CancellationToken)).IsNull();
    }

    [Test]
    public async Task RecordFailureAsync_RecordsItAndTellsAdmins()
    {
        // Act
        await CreateSubject(Monday).RecordFailureAsync("The backup failed. Disk full.", CancellationToken);

        // Assert
        BackupHealth? health = await CreateSubject(Monday).GetAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(health!.FailingSince).IsEqualTo(Monday);
            await Assert.That(health.Problem).IsEqualTo("The backup failed. Disk full.");

            await _notices.Received(1).NotifyAsync(Monday, "The backup failed. Disk full.",
                Arg.Any<CancellationToken>());
        }
    }

    [Test]
    public async Task RecordFailureAsync_AlreadyFailing_KeepsWhenItStarted()
    {
        // Arrange
        await CreateSubject(Monday).RecordFailureAsync("The backup failed. Disk full.", CancellationToken);

        // Act
        await CreateSubject(Tuesday).RecordFailureAsync("The backup failed. Still full.", CancellationToken);

        // Assert, the same start, so the notification's key is the same and admins aren't told twice
        BackupHealth? health = await CreateSubject(Tuesday).GetAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(health!.FailingSince).IsEqualTo(Monday);
            await Assert.That(health.Problem).IsEqualTo("The backup failed. Still full.");

            await _notices.Received(1).NotifyAsync(Monday, "The backup failed. Still full.",
                Arg.Any<CancellationToken>());
        }
    }

    [Test]
    public async Task RecordFailureAsync_LongProblem_KeepsAsMuchAsFits()
    {
        // Act
        await CreateSubject(Monday).RecordFailureAsync(new string('x', 5000), CancellationToken);

        // Assert
        BackupHealth? health = await CreateSubject(Monday).GetAsync(CancellationToken);
        await Assert.That(health!.Problem!.Length).IsEqualTo(2000);
    }

    [Test]
    public async Task RecordCheckAsync_Passed_RecordsItAndBackupsWorkAgain()
    {
        // Arrange
        await CreateSubject(Monday).RecordFailureAsync("The backup failed. Disk full.", CancellationToken);

        // Act
        await CreateSubject(Tuesday).RecordCheckAsync(BackupCheckResult.Passed(Backup), CancellationToken);

        // Assert
        BackupHealth? health = await CreateSubject(Tuesday).GetAsync(CancellationToken);
        await Assert.That(health).IsEqualTo(new BackupHealth(null, null, Tuesday, Backup, CheckPassed: true));
    }

    [Test]
    public async Task RecordCheckAsync_Failed_RecordsItAndTellsAdmins()
    {
        // Act
        await CreateSubject(Monday).RecordCheckAsync(
            BackupCheckResult.Failed(Backup, "pg_restore couldn't read the dump."), CancellationToken);

        // Assert
        BackupHealth? health = await CreateSubject(Monday).GetAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(health).IsEqualTo(new BackupHealth(Monday, "pg_restore couldn't read the dump.", Monday,
                Backup, CheckPassed: false));

            await _notices.Received(1).NotifyAsync(Monday, "pg_restore couldn't read the dump.",
                Arg.Any<CancellationToken>());
        }
    }

    [Test]
    public async Task RecordCheckAsync_NothingToCheck_LeavesAFailureAsItWas()
    {
        // Arrange
        await CreateSubject(Monday).RecordFailureAsync("The backup failed. Disk full.", CancellationToken);

        // Act
        await CreateSubject(Tuesday).RecordCheckAsync(BackupCheckResult.NothingToCheck, CancellationToken);

        // Assert
        BackupHealth? health = await CreateSubject(Tuesday).GetAsync(CancellationToken);

        await Assert.That(health).IsEqualTo(new BackupHealth(Monday, "The backup failed. Disk full.", Tuesday, null,
            CheckPassed: false));
    }

    [Test]
    public async Task RecordFailureThenPassingCheck_ReportsFailingThenNot()
    {
        // Arrange
        using MetricCollector<long> failing = _metrics.Collect<long>(FinTrackMetrics.BackupFailingName);

        // Act
        await CreateSubject(Monday).RecordFailureAsync("The backup failed. Disk full.", CancellationToken);
        await CreateSubject(Tuesday).RecordCheckAsync(BackupCheckResult.Passed(Backup), CancellationToken);

        // Assert
        await Assert.That(failing.GetMeasurementSnapshot().Select(static x => x.Value)).IsEquivalentTo([1L, 0L],
            TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task RecordCheckAsync_NothingToCheckWhileFailing_StillReportsFailing()
    {
        // Arrange
        await CreateSubject(Monday).RecordFailureAsync("The backup failed. Disk full.", CancellationToken);
        using MetricCollector<long> failing = _metrics.Collect<long>(FinTrackMetrics.BackupFailingName);

        // Act
        await CreateSubject(Tuesday).RecordCheckAsync(BackupCheckResult.NothingToCheck, CancellationToken);

        // Assert
        await Assert.That(failing.LastMeasurement!.Value).IsEqualTo(1);
    }

    [Test]
    public async Task ReportMetricsAsync_ABackupAndAFailure_ReportsBoth()
    {
        // Arrange
        string file = Path.Combine(Path.GetTempPath(), $"fintrack-backup-{Guid.NewGuid():N}.zip");
        await File.WriteAllBytesAsync(file, new byte[1500], CancellationToken);
        _backupFolder.Newest().Returns(new FolderBackup(Backup, file, Monday));
        await CreateSubject(Monday).RecordFailureAsync("The backup failed. Disk full.", CancellationToken);
        using MetricCollector<double> age = _metrics.Collect<double>(FinTrackMetrics.BackupNewestAgeName);
        using MetricCollector<long> size = _metrics.Collect<long>(FinTrackMetrics.BackupNewestSizeName);
        using MetricCollector<long> failing = _metrics.Collect<long>(FinTrackMetrics.BackupFailingName);

        try
        {
            // Act
            await CreateSubject(Monday).ReportMetricsAsync(CancellationToken);
            age.RecordObservableInstruments();

            // Assert
            using (Assert.Multiple())
            {
                await Assert.That(age.GetMeasurementSnapshot()).IsNotEmpty();
                await Assert.That(size.LastMeasurement!.Value).IsEqualTo(1500);
                await Assert.That(failing.LastMeasurement!.Value).IsEqualTo(1);
            }
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Test]
    public async Task ReportMetricsAsync_NothingYet_ReportsWorkingAndNoAge()
    {
        // Arrange
        using MetricCollector<double> age = _metrics.Collect<double>(FinTrackMetrics.BackupNewestAgeName);
        using MetricCollector<long> failing = _metrics.Collect<long>(FinTrackMetrics.BackupFailingName);

        // Act
        await CreateSubject(Monday).ReportMetricsAsync(CancellationToken);
        age.RecordObservableInstruments();

        // Assert, no age before the first backup, so an alert on it doesn't fire then
        using (Assert.Multiple())
        {
            await Assert.That(age.GetMeasurementSnapshot()).IsEmpty();
            await Assert.That(failing.LastMeasurement!.Value).IsEqualTo(0);
        }
    }

    [Test]
    public async Task ReportMetricsAsync_NewestGoneSinceListed_ReportsNoSize()
    {
        // Arrange
        _backupFolder.Newest().Returns(new FolderBackup(Backup,
            Path.Combine(Path.GetTempPath(), $"gone-{Guid.NewGuid():N}.zip"), Monday));

        using MetricCollector<long> size = _metrics.Collect<long>(FinTrackMetrics.BackupNewestSizeName);

        // Act
        await CreateSubject(Monday).ReportMetricsAsync(CancellationToken);

        // Assert
        await Assert.That(size.GetMeasurementSnapshot()).IsEmpty();
    }

    [After(Test)]
    public void DisposeMetrics() => _metrics.Dispose();

    private BackupHealthService CreateSubject(DateTime now) =>
        new(DbContextFactory, _notices, _backupFolder, _metrics.Metrics, new FixedTimeProvider(now),
            new CapturingLogger<BackupHealthService>());
}
