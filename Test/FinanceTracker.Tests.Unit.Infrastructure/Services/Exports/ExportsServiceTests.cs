using System.Text;
using FinanceTracker.Contracts.Exports;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Exports;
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

    private ExportsService BuildSubject() =>
        new(_transactionsService, BackupWriterTests.BuildWriter(transactions: _transactionsService),
            StatementBuilderTests.BuildBuilder(),
            new StatementPeriods(Substitute.For<ICurrentUser>(),
                Substitute.For<IDbContextFactory<FinanceTrackerContext>>(), NullLogger<StatementPeriods>.Instance,
                TimeProvider.System),
            ReportDocumentBuilderTests.BuildBuilder(), Substitute.For<IReviewService>(), _netWorthService,
            new FixedTimeProvider(DateTime.UtcNow), Substitute.For<ICurrentUser>(),
            _logger);
}
