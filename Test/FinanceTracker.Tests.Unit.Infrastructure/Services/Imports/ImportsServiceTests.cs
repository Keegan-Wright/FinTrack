using System.Globalization;
using System.Text;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Imports;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Documents;
using FinanceTracker.Domain.Imports;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Bills;
using FinanceTracker.Infrastructure.Documents;
using FinanceTracker.Infrastructure.Imports;
using FinanceTracker.Infrastructure.OpenBanking.Balances;
using FinanceTracker.Infrastructure.OpenBanking.Transfers;
using FinanceTracker.Infrastructure.PaydayAllocations;
using FinanceTracker.Infrastructure.PayPeriods;
using FinanceTracker.Infrastructure.Rules;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Fakers;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Imports;

public class ImportsServiceTests : InfrastructureTestBase
{
    private const string Username = "primary";
    private const string OtherUsername = "secondary";

    private static readonly DateTime Now = new(2026, 12, 16, 12, 0, 0, DateTimeKind.Utc);
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46];

    private const string ThreeRows = """
        Date,Description,Amount
        03/12/2026,COFFEE SHOP,-12.50
        03/12/2026,BOOK SHOP,-8.00
        30/11/2026,PHONE CO,-20.00
        """;

    private readonly IRuleApplicationService _rules = Substitute.For<IRuleApplicationService>();
    private readonly ITransferMatchingService _transfers = Substitute.For<ITransferMatchingService>();
    private readonly IBillSyncService _bills = Substitute.For<IBillSyncService>();
    private readonly IPaySyncService _pay = Substitute.For<IPaySyncService>();
    private readonly IPaydayAllocationSyncService _payday = Substitute.For<IPaydayAllocationSyncService>();
    private readonly IBalanceSnapshotService _balances = Substitute.For<IBalanceSnapshotService>();
    private readonly IDocumentFileStore _documentFiles = Substitute.For<IDocumentFileStore>();

    [Before(Test)]
    public async Task SeedAsync()
    {
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankConnectionScenario.WithConnection("other-bank", OtherUsername))
            .Do(s => s.BankAccountScenario.WithAccount("current", "bank", (userId, connectionId) =>
                new BankAccount(userId, connectionId, "acc-current", "TRANSACTION", "Current", "GBP")))
            .Do(s => s.BankAccountScenario.WithAccount("card", "bank", (userId, connectionId) =>
                new BankAccount(userId, connectionId, "acc-card", "CREDIT_CARD", "Card", "GBP",
                    BankAccountKind.Card)))
            .Do(s => s.BankAccountScenario.WithAccount("theirs", "other-bank", (userId, connectionId) =>
                new BankAccount(userId, connectionId, "acc-theirs", "TRANSACTION", "Theirs", "GBP")));
    }

    [Test]
    public async Task GetImportAccountsAsync_ListsTheUsersOwnAccountsAndCards()
    {
        // Act
        List<ImportAccount> accounts = await BuildSubject(Username).GetImportAccountsAsync(CancellationToken);

        // Assert
        await Assert.That(accounts.Select(static x => (x.Name, x.IsCard)))
            .IsEquivalentTo([("Card", true), ("Current", false)], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task PreviewImportAsync_AnotherUsersAccount_IsNotFound()
    {
        // Act
        Task Preview() => PreviewAsync("theirs", "Date,Description,Amount\n03/12/2026,SHOP,-1.00");

        // Assert
        await Assert.That(Preview).Throws<NotFoundException>();
    }

    [Test]
    public async Task PreviewImportAsync_AnEmptyFile_IsRefused()
    {
        // Act
        Task Preview() => PreviewAsync("current", "");

        // Assert
        await Assert.That(Preview).Throws<DomainRuleException>().WithMessage("The file is empty.");
    }

    [Test]
    public async Task PreviewImportAsync_AFileTooBig_IsRefused()
    {
        // Arrange
        byte[] content = new byte[FileUploads.MaxSize + 1];

        // Act
        Task Preview() => BuildSubject(Username).PreviewImportAsync(Scenario.AccountMappings["current"], "big.csv",
            new MemoryStream(content), null, CancellationToken);

        // Assert
        await Assert.That(Preview).Throws<DomainRuleException>().WithMessage("A file can be up to 10 MB.");
    }

    [Test]
    public async Task PreviewImportAsync_SaysHowManyTheDaysAndTotals_ShowingOnlyTheFirst()
    {
        // Arrange, a coffee every day from 1 Jan 2026 and one wage
        using CultureScope scope = new("en-GB");
        StringBuilder csv = new("Date,Description,Amount\n");
        DateOnly first = new(2026, 1, 1);

        for (int day = 0; day < 250; day++)
        {
            csv.Append(CultureInfo.InvariantCulture, $"{first.AddDays(day):dd/MM/yyyy},COFFEE SHOP,-2.00\n");
        }

        csv.Append("01/02/2026,EXAMPLE LTD,1500.00\n");
        csv.Append("02/02/2026,BOOK SHOP,twelve\n");

        // Act
        ImportPreview preview = await PreviewAsync("current", csv.ToString());

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(preview.Format).IsEqualTo(ImportFormat.Csv);
            await Assert.That(preview.RowCount).IsEqualTo(251);
            await Assert.That(preview.Rows).Count().IsEqualTo(ImportPreview.MaxRows);
            await Assert.That((preview.From, preview.To)).IsEqualTo(((DateOnly?)first, (DateOnly?)first.AddDays(249)));
            await Assert.That((preview.MoneyIn, preview.MoneyOut)).IsEqualTo((1500.00m, 500.00m));
            await Assert.That(preview.ProblemCount).IsEqualTo(1);
        }
    }

    [Test]
    public async Task PreviewImportAsync_MatchesTransactionsAlreadyInTheAccount()
    {
        // Arrange
        using CultureScope scope = new("en-GB");

        await SeedSyncedAsync();

        // Act
        ImportPreview preview = await PreviewAsync("current", ThreeRows);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(preview.Rows.Select(static x => (x.Description, x.Match?.Kind, x.Match?.Description)))
                .IsEquivalentTo(
                [
                    ("COFFEE SHOP", (ImportMatchKind?)ImportMatchKind.Same, "Coffee Shop Ltd"),
                    ("BOOK SHOP", ImportMatchKind.Possible, "Something else"),
                    ("PHONE CO", null, null)
                ]);

            await Assert.That((preview.AlreadyHereCount, preview.PossiblyHereCount)).IsEqualTo((1, 1));
            await Assert.That(preview.LooksReversed).IsFalse();
        }
    }

    [Test]
    public async Task PreviewImportAsync_ACardFileMostlyMoneyIn_LooksReversed()
    {
        // Arrange
        using CultureScope scope = new("en-GB");

        string csv = """
            Date,Description,Amount
            01/12/2026,COFFEE SHOP,3.50
            02/12/2026,BOOK SHOP,12.00
            03/12/2026,FUEL STATION,60.00
            04/12/2026,SUPERMARKET,45.10
            05/12/2026,CINEMA,18.00
            06/12/2026,PAYMENT RECEIVED,-100.00
            """;

        // Act
        ImportPreview preview = await PreviewAsync("card", csv);

        // Assert
        await Assert.That(preview.LooksReversed).IsTrue();
    }

    [Test]
    [Arguments(false, 1)]
    [Arguments(true, 2)]
    public async Task ImportAsync_BringsInWhatsNewThenRunsWhatASyncRuns(bool includePossible, int added)
    {
        // Arrange
        using CultureScope scope = new("en-GB");
        await SeedSyncedAsync();
        Guid accountId = Scenario.AccountMappings["current"];

        // Act
        ImportResult result = await ImportAsync("current", ThreeRows, includePossible);

        // Assert
        List<BankTransaction> imported = await ImportedAsync();
        TransactionImport import = await SingleImportAsync();

        using (Assert.Multiple())
        {
            await Assert.That((result.Added, result.Skipped)).IsEqualTo((added, 3 - added));
            await Assert.That(result.ImportId).IsEqualTo(import.Id);
            await Assert.That(imported).Count().IsEqualTo(added);
            await Assert.That(imported).All().Satisfy(static x => x.ImportId, x => x.IsEqualTo(result.ImportId));

            await Assert.That(imported).All().Satisfy(
                static x => x.ExternalId.StartsWith(ImportRowIds.Prefix, StringComparison.Ordinal),
                static x => x.IsTrue());

            await Assert.That(imported.Single(static x => x.Description == "PHONE CO").OccurredAt)
                .IsEqualTo(new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc));

            await Assert.That((import.AccountId, import.FileName, import.TransactionCount))
                .IsEqualTo((accountId, "file.csv", added));
        }

        await _rules.Received(1).ApplyChangesAsync(Arg.Any<DateTime>(), Arg.Any<CancellationToken>());
        await _transfers.Received(1).MatchChangesAsync(Arg.Any<CancellationToken>());
        await _bills.Received(1).SyncAsync(Arg.Any<CancellationToken>());
        await _pay.Received(1).SyncAsync(Arg.Any<CancellationToken>());
        await _payday.Received(1).RefreshAsync(Arg.Any<CancellationToken>());
        await _balances.Received(1).RebuildHistoryAsync(accountId, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task ImportAsync_TheSameFileAgain_HasNothingNew()
    {
        // Arrange
        using CultureScope scope = new("en-GB");
        await ImportAsync("current", ThreeRows, includePossible: false);

        // Act
        Task Again() => ImportAsync("current", ThreeRows, includePossible: false);

        // Assert
        await Assert.That(Again).Throws<DomainRuleException>().WithMessage("There's nothing new to import.");
    }

    [Test]
    public async Task ImportAsync_AStepAfterFails_StillImports()
    {
        // Arrange
        using CultureScope scope = new("en-GB");

        _rules.ApplyChangesAsync(Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("Rules broke"));

        // Act
        ImportResult result = await ImportAsync("current", ThreeRows, includePossible: false);

        // Assert
        await Assert.That(result.Added).IsEqualTo(3);
        await _balances.Received(1).RebuildHistoryAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task PreviewImportAsync_AfterAnImport_ReadsTheNextFileTheSameWay()
    {
        // Arrange, money out written as positive, which a guess wouldn't know
        using CultureScope scope = new("en-GB");

        ImportOptions options = new()
        {
            HasHeader = true, Date = 0, Description = 1, Amount = 2, DateFormat = "dd/MM/yyyy",
            MoneyOutIsPositive = true
        };

        await BuildSubject(Username).ImportAsync(Scenario.AccountMappings["current"], "first.csv",
            Content(ThreeRows), options, includePossible: false, CancellationToken);

        string next = """
            Date,Description,Amount
            04/12/2026,CINEMA,18.00
            """;

        // Act
        ImportPreview preview = await PreviewAsync("current", next);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(preview.Options!.MoneyOutIsPositive).IsTrue();
            await Assert.That(preview.Rows.Single().Amount).IsEqualTo(-18.00m);
        }
    }

    [Test]
    public async Task GetImportsAsync_ListsThemNewestFirst_WithHowManyTheUserAddedTo()
    {
        // Arrange
        using CultureScope scope = new("en-GB");
        await ImportAsync("current", ThreeRows, includePossible: false);
        await ImportAsync("card", "Date,Description,Amount\n05/12/2026,CINEMA,-18.00", includePossible: false);
        await ChangeAsync(static x => x.ChangeNote("Birthday"), "COFFEE SHOP");

        // Act
        List<PastImport> imports = await BuildSubject(Username).GetImportsAsync(CancellationToken);

        // Assert
        await Assert.That(imports.Select(static x => (x.AccountName, x.TransactionCount, x.ChangedCount)))
            .IsEquivalentTo([("Card", 1, 0), ("Current", 3, 1)], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task UndoImportAsync_DeletesItsTransactionsAndDocuments_ThenRunsWhatASyncRuns()
    {
        // Arrange
        using CultureScope scope = new("en-GB");
        ImportResult result = await ImportAsync("current", ThreeRows, includePossible: false);
        Guid documentId = await AttachDocumentAsync("COFFEE SHOP");
        _balances.ClearReceivedCalls();

        // Act
        await BuildSubject(Username).UndoImportAsync(result.ImportId, CancellationToken);

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(await context.BankTransactions.CountAsync(CancellationToken)).IsEqualTo(0);
            await Assert.That(await context.TransactionImports.CountAsync(CancellationToken)).IsEqualTo(0);
            await Assert.That(await context.Documents.CountAsync(CancellationToken)).IsEqualTo(0);
        }

        _documentFiles.Received(1).Delete(documentId);

        await _balances.Received(1).RebuildHistoryAsync(Scenario.AccountMappings["current"],
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task UndoImportAsync_AnotherUsersImport_IsNotFound()
    {
        // Arrange
        using CultureScope scope = new("en-GB");
        ImportResult result = await ImportAsync("current", ThreeRows, includePossible: false);

        // Act
        Task Undo() => BuildSubject(OtherUsername).UndoImportAsync(result.ImportId, CancellationToken);

        // Assert
        await Assert.That(Undo).Throws<NotFoundException>();
    }

    private Task<TestingScenario> SeedSyncedAsync() =>
        Scenario.Do(s => s.TransactionScenario.WithTransactions("current",
        [
            Synced("tx-1", "Coffee Shop Ltd", -12.50m, new DateTime(2026, 12, 3, 9, 0, 0, DateTimeKind.Utc)),
            Synced("tx-2", "Something else", -8.00m, new DateTime(2026, 12, 2, 9, 0, 0, DateTimeKind.Utc)),
            Synced("tx-3", "PHONE CO", -20.00m, new DateTime(2026, 11, 20, 9, 0, 0, DateTimeKind.Utc))
        ]));

    private Task<ImportResult> ImportAsync(string accountName, string content, bool includePossible) =>
        BuildSubject(Username).ImportAsync(Scenario.AccountMappings[accountName], "file.csv", Content(content), null,
            includePossible, CancellationToken);

    private async Task<List<BankTransaction>> ImportedAsync()
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        return await context.BankTransactions.Where(static x => x.ImportId != null).ToListAsync(CancellationToken);
    }

    private async Task<TransactionImport> SingleImportAsync()
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        return await context.TransactionImports.SingleAsync(CancellationToken);
    }

    private async Task ChangeAsync(Func<BankTransaction, bool> change, string description)
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        List<BankTransaction> transactions = await context.BankTransactions.ToListAsync(CancellationToken);
        change(transactions.Single(x => x.Description == description));
        await context.SaveChangesAsync(CancellationToken);
    }

    private async Task<Guid> AttachDocumentAsync(string description)
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        List<BankTransaction> transactions = await context.BankTransactions.ToListAsync(CancellationToken);
        BankTransaction transaction = transactions.Single(x => x.Description == description);

        Document document = Document.Attach(transaction.UserId, transaction, 0, DocumentKind.Receipt, "a.jpg", Jpeg);
        context.Documents.Add(document);
        await context.SaveChangesAsync(CancellationToken);

        return document.Id;
    }

    private static MemoryStream Content(string content) => new(Encoding.UTF8.GetBytes(content));

    private static TransactionDetails Synced(string externalId, string description, decimal amount,
        DateTime occurredAt) =>
        new TransactionDetailsFaker().Generate() with
        {
            ExternalId = externalId,
            Description = description,
            Amount = amount,
            OccurredAt = occurredAt,
            Metadata = TransactionMetadata.None
        };

    [Test]
    [Arguments("EUR", "EUR")]
    [Arguments("gbp", null)]
    public async Task PreviewImportAsync_OfxInACurrency_SaysWhenItIsntTheAccounts(string fileCurrency,
        string? expected)
    {
        // Arrange
        string ofx = $"""
            <OFX>
            <BANKMSGSRSV1><STMTTRNRS><STMTRS>
            <CURDEF>{fileCurrency}
            <BANKTRANLIST>
            <STMTTRN>
            <TRNTYPE>DEBIT
            <DTPOSTED>20261203
            <TRNAMT>-12.50
            <FITID>A0001
            <NAME>SHOP
            </STMTTRN>
            </BANKTRANLIST>
            </STMTRS></STMTTRNRS></BANKMSGSRSV1>
            </OFX>
            """;

        // Act
        ImportPreview preview = await PreviewAsync("current", ofx);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(preview.RowCount).IsEqualTo(1);
            await Assert.That(preview.Currency).IsEqualTo("GBP");
            await Assert.That(preview.FileCurrency).IsEqualTo(expected);
        }
    }

    private Task<ImportPreview> PreviewAsync(string accountName, string content) =>
        BuildSubject(Username).PreviewImportAsync(Scenario.AccountMappings[accountName], "file.csv",
            Content(content), null, CancellationToken);

    private ImportsService BuildSubject(string username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<ImportsService>.Instance,
            new AccountScope(CurrentUserFor(username)), new FixedTimeProvider(Now, TimeZoneInfo.Utc), _rules,
            _transfers, _bills, _pay, _payday, _balances, _documentFiles);
}
