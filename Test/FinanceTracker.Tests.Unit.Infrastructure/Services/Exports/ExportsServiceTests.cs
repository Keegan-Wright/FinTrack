using System.IO.Compression;
using System.Text;
using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.EmergencyPacks;
using FinanceTracker.Contracts.Exports;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.EmergencyPacks;
using FinanceTracker.Infrastructure.Exports;
using FinanceTracker.Infrastructure.OtherApps;
using FinanceTracker.Infrastructure.Exports.Statements;
using FinanceTracker.Tests.Unit.Infrastructure.Services.NetWorth;
using FinanceTracker.Tests.Unit.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Testing;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Exports;

public class ExportsServiceTests : UnitTestBase
{
    private readonly ITransactionsService _transactionsService = Substitute.For<ITransactionsService>();
    private readonly INetWorthService _netWorthService = Substitute.For<INetWorthService>();
    private readonly FakeLogger<ExportsService> _logger = new();
    private readonly IEmergencyPackStore _emergencyPackStore = Substitute.For<IEmergencyPackStore>();
    private readonly IEmergencyPackBuilder _emergencyPackBuilder = Substitute.For<IEmergencyPackBuilder>();

    [Test]
    public async Task WriteBackupAsync_WithAPassword_LogsTheExportButNeverThePassword()
    {
        // Arrange
        const string password = "Placeholder backup password";
        using MemoryStream destination = new();

        // Act
        await BuildSubject().WriteBackupAsync(new ExportBackup { Password = password, ConfirmPassword = password },
            destination, CancellationToken);

        // Assert, neither the message nor any of its values
        IReadOnlyList<FakeLogRecord> logged = _logger.Collector.GetSnapshot();

        using (Assert.Multiple())
        {
            await Assert.That(logged.Select(static x => x.Message)).Contains(static x =>
                x.Contains("a password protected backup", StringComparison.Ordinal));

            await Assert.That(logged.SelectMany(static x => x.StructuredState ?? [])
                    .Select(static x => x.Value ?? string.Empty)
                    .Concat(logged.Select(static x => x.Message)))
                .DoesNotContain(static x => x.Contains(password, StringComparison.Ordinal));
        }
    }

    [Test]
    public async Task WriteTransactionsCsvAsync_WritesTheHeaderThenAWindowsLineForEachTransactionTheFiltersFind()
    {
        // Arrange
        FilterTransactions filter = new() { SearchTerm = "shop" };

        _transactionsService.GetAllTransactionsAsync(filter, Arg.Any<CancellationToken>()).Returns(new[]
        {
            TransactionCsvTests.Transaction("SHOP ONE", -1m),
            TransactionCsvTests.Transaction("SHOP TWO", -2m)
        }.ToAsyncEnumerable());

        using MemoryStream destination = new();

        // Act
        await BuildSubject().WriteTransactionsCsvAsync(filter, destination, CancellationToken);

        // Assert
        string[] lines = TransactionCsvTests.Lines(destination.ToArray());

        using (Assert.Multiple())
        {
            await Assert.That(lines.Length).IsEqualTo(3);
            await Assert.That(lines[0]).IsEqualTo(TransactionCsvTests.Header);
            await Assert.That(lines[1]).Contains("SHOP ONE");
            await Assert.That(lines[2]).Contains("SHOP TWO");
        }
    }

    [Test]
    public async Task WriteTransactionsCsvAsync_NothingFound_IsJustTheHeader()
    {
        // Arrange
        _transactionsService.GetAllTransactionsAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>())
            .Returns(AsyncEnumerable.Empty<Transaction>());

        using MemoryStream destination = new();

        // Act
        await BuildSubject().WriteTransactionsCsvAsync(new FilterTransactions(), destination, CancellationToken);

        // Assert
        await Assert.That(Encoding.UTF8.GetString(destination.ToArray()).TrimStart('﻿'))
            .IsEqualTo(TransactionCsvTests.Header + "\r\n");
    }

    [Test]
    public async Task WriteProjectionAsync_WritesAPdfOfTheProjectionWithTheWhatIfTried()
    {
        // Arrange
        using CultureScope culture = new();
        ProjectionWhatIf whatIf = new() { ExtraMonthlySaving = 200m };

        _netWorthService.GetProjectionAsync(whatIf, Arg.Any<CancellationToken>())
            .Returns(ProjectionDocumentTests.Projection());

        using MemoryStream destination = new();

        // Act
        await BuildSubject().WriteProjectionAsync(whatIf, destination, CancellationToken);

        // Assert
        await Assert.That(Encoding.ASCII.GetString(destination.ToArray(), 0, 5)).IsEqualTo("%PDF-");
    }

    [Test]
    public async Task WriteNetWorthAsync_WritesAPdfOfTheNetWorthFromTheDayGiven()
    {
        // Arrange
        using CultureScope culture = new();
        DateOnly from = new(2026, 9, 21);
        _netWorthService.GetNetWorthAsync(from, Arg.Any<CancellationToken>()).Returns(NetWorthDocumentTests.History());
        using MemoryStream destination = new();

        // Act
        await BuildSubject().WriteNetWorthAsync(from, destination, CancellationToken);

        // Assert
        await Assert.That(Encoding.ASCII.GetString(destination.ToArray(), 0, 5)).IsEqualTo("%PDF-");
    }

    [Test]
    public async Task WriteEmergencyPackAsync_WithAPassword_IsAnAes256ZipOfThePdf_AndNotesItWasMade()
    {
        // Arrange
        const string password = "Placeholder pack password";
        PackContent();
        using MemoryStream destination = new();

        // Act
        await BuildSubject().WriteEmergencyPackAsync(
            new ExportEmergencyPack { Password = password, ConfirmPassword = password }, destination,
            CancellationToken);

        // Assert
        destination.Position = 0;
        using ZipArchive zip = new(destination, ZipArchiveMode.Read);
        ZipArchiveEntry pdf = zip.Entries.Single();

        using (Assert.Multiple())
        {
            await Assert.That(pdf.FullName).IsEqualTo(ExportFileNames.EmergencyPackPdf);
            await Assert.That(pdf.EncryptionMethod).IsEqualTo(ZipEncryptionMethod.Aes256);
            await Assert.That(StartOf(pdf, password)).IsEqualTo("%PDF-");
            await Assert.That(() => pdf.Open()).Throws<InvalidDataException>();
            await _emergencyPackStore.Received(1).MadeAsync(Arg.Any<DateOnly>(), Arg.Any<CancellationToken>());
            await Assert.That(_logger.LatestRecord.Message).DoesNotContain("Jane Doe");
        }
    }

    [Test]
    public async Task WriteEmergencyPackAsync_WithoutAPassword_IsAPlainZipOfThePdf()
    {
        // Arrange
        PackContent();
        using MemoryStream destination = new();

        // Act
        await BuildSubject().WriteEmergencyPackAsync(new ExportEmergencyPack(), destination, CancellationToken);

        // Assert
        destination.Position = 0;
        using ZipArchive zip = new(destination, ZipArchiveMode.Read);
        ZipArchiveEntry pdf = zip.Entries.Single();

        using (Assert.Multiple())
        {
            await Assert.That(pdf.EncryptionMethod).IsEqualTo(ZipEncryptionMethod.None);
            await Assert.That(StartOf(pdf, null)).IsEqualTo("%PDF-");
        }
    }

    private void PackContent() =>
        _emergencyPackBuilder.BuildAsync(Arg.Any<DateOnly>(), Arg.Any<CancellationToken>()).Returns(
            new EmergencyPackContent("Alex Smith", new DateOnly(2026, 12, 21),
                [new FinanceTracker.Domain.EmergencyPacks.PackContact("Jane Doe", "Solicitor", "01234 567890", null)],
                "The will is with the solicitor",
                [new PackRow("Current", "Example Bank", "Ending 1234", "Joint")], [],
                [new PackRow("Car insurance", "Insurance · Example Insurer", "POL-0000", null)], [], []));

    private static string StartOf(ZipArchiveEntry entry, string? password)
    {
        using Stream stream = password is null ? entry.Open() : entry.Open(password);
        byte[] start = new byte[5];
        stream.ReadExactly(start);

        return Encoding.ASCII.GetString(start);
    }

    private ExportsService BuildSubject() =>
        new(_transactionsService, BackupWriterTests.BuildWriter(transactions: _transactionsService),
            Substitute.For<IAppExporter>(), StatementBuilderTests.BuildBuilder(),
            new StatementPeriods(Substitute.For<ICurrentUser>(),
                Substitute.For<IDbContextFactory<FinanceTrackerContext>>(), NullLogger<StatementPeriods>.Instance,
                TimeProvider.System),
            ReportDocumentBuilderTests.BuildBuilder(), Substitute.For<IReviewService>(), _netWorthService,
            _emergencyPackStore, _emergencyPackBuilder,
            new FixedTimeProvider(DateTime.UtcNow), Substitute.For<ICurrentUser>(),
            _logger);
}
