using System.IO.Compression;
using System.Text.Json;
using FinanceTracker.Contracts.Account;
using FinanceTracker.Contracts.Bills;
using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.Calendar;
using FinanceTracker.Contracts.Debts;
using FinanceTracker.Contracts.Documents;
using FinanceTracker.Contracts.EmergencyPacks;
using FinanceTracker.Contracts.Exports;
using FinanceTracker.Contracts.HouseholdMember;
using FinanceTracker.Contracts.Imports;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Contracts.PayPeriods;
using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Contracts.Renewals;
using FinanceTracker.Contracts.Rules;
using FinanceTracker.Contracts.SavingsGoals;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.TaxYears;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Infrastructure.Common.Exports;
using FinanceTracker.Infrastructure.EmergencyPacks;
using FinanceTracker.Infrastructure.Exports;
using FinanceTracker.Tests.Unit.Shared;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Exports;

public class BackupWriterTests : UnitTestBase
{
    private static readonly DateTime Now = new(2026, 11, 4, 12, 0, 0, DateTimeKind.Utc);
    private const string Password = "Placeholder backup password";

    private static readonly byte[] TillContent = [0xFF, 0xD8, 0xFF, 0xE0, 0x01, 0x02];

    private static readonly Document Till = new()
    {
        Id = Guid.NewGuid(),
        TransactionId = Guid.NewGuid(),
        Kind = DocumentKind.Warranty,
        FileName = "till receipt.jpg",
        ContentType = "image/jpeg",
        Size = 6,
        AddedAt = Now,
        Text = "KITCHEN SHOP\nKettle 49.99"
    };

    // As the backup writes it, enums as their names
    private static readonly JsonSerializerOptions BackupJson = new(JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    private static readonly ExportBackup Protected = new() { Password = Password, ConfirmPassword = Password };

    private static readonly string[] Files =
    [
        "accounts.json", "transactions.json", "transactions.csv", "imports.json", "bills.json", "budgets.json",
            "budget-moves.json",
        "debts.json",
        "savings-goals.json", "rules.json", "tags.json", "tag-group-split.json", "place-renames.json",
        "money-owed.json",
        "settle-up.json",
        "saved-views.json",
        "calendar-events.json", "household.json", "pay.json",
        "payday-allocation.json", "net-worth.json", "assets.json", "renewals.json", "emergency-pack.json",
            "tax-year.json",
        "balance-history.json"
    ];

    private readonly ITransactionsService _transactionsService = Substitute.For<ITransactionsService>();
    private readonly IAccountService _accountService = Substitute.For<IAccountService>();

    public BackupWriterTests()
    {
        _transactionsService.GetAllTransactionsAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>())
            .Returns(_ => new[]
            {
                TransactionCsvTests.Transaction("COFFEE SHOP", -3.5m),
                TransactionCsvTests.Transaction("RENT", -800m)
            }.ToAsyncEnumerable());

        _accountService.GetAccountsAndMostRecentTransactionsAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<AccountAndTransactions>());
    }

    [Test]
    public async Task WriteAsync_HasAFileForEachKindOfDataAndAManifestCountingThem()
    {
        // Act
        using ZipArchive zip = await WriteAsync();

        // Assert
        BackupManifest manifest = Read<BackupManifest>(zip, "manifest.json");

        using (Assert.Multiple())
        {
            await Assert.That(zip.Entries.Select(static x => x.FullName)).IsEquivalentTo([.. Files, "manifest.json"]);
            await Assert.That(manifest.Format).IsEqualTo("fintrack-backup");
            await Assert.That(manifest.FormatVersion).IsEqualTo(1);
            await Assert.That(manifest.ExportedAt).IsEqualTo(new DateTimeOffset(Now));
            await Assert.That(manifest.Files.Keys).IsEquivalentTo(Files);
            await Assert.That(manifest.Files["transactions.json"]).IsEqualTo(2);
            await Assert.That(manifest.Files["transactions.csv"]).IsEqualTo(2);
            await Assert.That(manifest.Files["bills.json"]).IsEqualTo(0);
            await Assert.That(manifest.Files["pay.json"]).IsEqualTo(1);
        }
    }

    [Test]
    public async Task WriteAsync_WithAModuleSection_AddsItsFileEncryptedAndCountsIt()
    {
        // Arrange
        IBackupSection section = Substitute.For<IBackupSection>();
        section.FileName.Returns("module.json");

        section.ReadAsync(Arg.Any<CancellationToken>())
            .Returns(new BackupSectionData(new { Setting = "On" }, Records: 1));

        MemoryStream backup = new();

        // Act
        await BuildWriter(_transactionsService, _accountService, sections: section)
            .WriteAsync(backup, Protected, CancellationToken);

        // Assert
        backup.Position = 0;
        using ZipArchive zip = new(backup, ZipArchiveMode.Read);

        BackupManifest manifest = JsonSerializer.Deserialize<BackupManifest>(
            Bytes(zip, "manifest.json", Password), JsonSerializerOptions.Web)!;

        using (Assert.Multiple())
        {
            await Assert.That(zip.GetEntry("module.json")!.EncryptionMethod).IsEqualTo(ZipEncryptionMethod.Aes256);
            await Assert.That(manifest.Files["module.json"]).IsEqualTo(1);

            await Assert.That(System.Text.Encoding.UTF8.GetString(Bytes(zip, "module.json", Password)))
                .Contains("\"setting\": \"On\"");
        }
    }

    [Test]
    public async Task WriteAsync_WithAPassword_EveryFileIsAes256AndOpensOnlyWithIt()
    {
        // Act
        using ZipArchive zip = await WriteAsync(Password);

        // Assert
        ZipArchiveEntry manifest = zip.GetEntry("manifest.json")!;

        using (Assert.Multiple())
        {
            await Assert.That(zip.Entries.Select(static x => x.EncryptionMethod).Distinct())
                .IsEquivalentTo([ZipEncryptionMethod.Aes256]);

            await Assert.That(JsonSerializer.Deserialize<BackupManifest>(Bytes(zip, "manifest.json", Password),
                JsonSerializerOptions.Web)!.Files).Count().IsEqualTo(Files.Length);

            await Assert.That(() => manifest.Open("Placeholder-wrong-password")).Throws<InvalidDataException>();
            await Assert.That(() => manifest.Open()).Throws<InvalidDataException>();
        }
    }

    [Test]
    public async Task WriteAsync_WithoutAPassword_NoFileIsEncrypted()
    {
        // Act
        using ZipArchive zip = await WriteAsync();

        // Assert
        await Assert.That(zip.Entries.Select(static x => x.EncryptionMethod).Distinct())
            .IsEquivalentTo([ZipEncryptionMethod.None]);
    }

    [Test]
    public async Task WriteAsync_IntoAStreamThatRefusesSynchronousWrites_WritesTheWholeZip()
    {
        // Arrange, as an HTTP response body is, which the backup is written straight into
        AsyncWritesOnlyStream response = new();

        // Act
        await BuildWriter(_transactionsService, _accountService).WriteAsync(response, Protected, CancellationToken);

        // Assert
        response.Written.Position = 0;
        using ZipArchive zip = new(response.Written, ZipArchiveMode.Read);
        await Assert.That(zip.Entries.Select(static x => x.FullName)).IsEquivalentTo([.. Files, "manifest.json"]);
    }

    [Test]
    public async Task WriteAsync_HasEveryTransactionAsJsonAndAsTheSpreadsheet()
    {
        // Act
        using ZipArchive zip = await WriteAsync();

        // Assert
        using JsonDocument transactions = JsonDocument.Parse(Text(zip, "transactions.json"));
        string[] csv = TransactionCsvTests.Lines(Bytes(zip, "transactions.csv"));

        using (Assert.Multiple())
        {
            await Assert.That(transactions.RootElement.EnumerateArray()
                    .Select(static x => x.GetProperty("description").GetString()!))
                .IsEquivalentTo(["COFFEE SHOP", "RENT"]);

            await Assert.That(csv[0]).IsEqualTo(TransactionCsvTests.Header);
            await Assert.That(csv.Length).IsEqualTo(3);
        }

        // Every transaction, not just a page's filters
        _transactionsService.Received(2).GetAllTransactionsAsync(
            Arg.Is<FilterTransactions>(static x => x.SearchTerm == null), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task WriteAsync_AccountsLeaveTheirTransactionsToTheirOwnFile()
    {
        // Act
        using ZipArchive zip = await WriteAsync();

        // Assert
        _accountService.Received(1).GetAccountsAndMostRecentTransactionsAsync(0, Arg.Any<CancellationToken>());
        await Assert.That(Text(zip, "accounts.json").Trim()).IsEqualTo("[]");
    }

    [Test]
    public async Task WriteAsync_ListsTheFilesImported()
    {
        // Arrange
        PastImport past = new()
        {
            Id = Guid.NewGuid(),
            AccountId = Guid.NewGuid(),
            AccountName = "Main",
            FileName = "statement.csv",
            ImportedAt = Now,
            From = new DateOnly(2026, 10, 1),
            To = new DateOnly(2026, 10, 31),
            TransactionCount = 34
        };

        IImportsService imports = Substitute.For<IImportsService>();
        imports.GetImportsAsync(Arg.Any<CancellationToken>()).Returns([past]);
        MemoryStream backup = new();

        // Act
        await BuildWriter(_transactionsService, _accountService, imports: imports)
            .WriteAsync(backup, new ExportBackup(), CancellationToken);

        // Assert
        backup.Position = 0;
        using ZipArchive zip = new(backup, ZipArchiveMode.Read);
        List<PastImport> listed = Read<List<PastImport>>(zip, "imports.json");

        using (Assert.Multiple())
        {
            await Assert.That(listed.Select(static x => (x.Id, x.FileName, x.TransactionCount)))
                .IsEquivalentTo([(past.Id, "statement.csv", 34)]);

            await Assert.That(Read<BackupManifest>(zip, "manifest.json").Files["imports.json"]).IsEqualTo(1);
        }
    }

    [Test]
    public async Task WriteAsync_WithoutDocuments_LeavesThemOut()
    {
        // Arrange
        IDocumentsService documents = DocumentsWith(Till);
        MemoryStream backup = new();

        // Act
        await BuildWriter(_transactionsService, _accountService, documents)
            .WriteAsync(backup, new ExportBackup(), CancellationToken);

        // Assert
        backup.Position = 0;
        using ZipArchive zip = new(backup, ZipArchiveMode.Read);

        using (Assert.Multiple())
        {
            await Assert.That(zip.Entries.Select(static x => x.FullName)).IsEquivalentTo([.. Files, "manifest.json"]);
            await documents.DidNotReceive().GetDocumentedTransactionsAsync(Arg.Any<CancellationToken>());
        }
    }

    [Test]
    public async Task WriteAsync_WithDocuments_AddsEachFileUnderItsNameAndListsThem()
    {
        // Arrange
        IDocumentsService documents = DocumentsWith(Till);
        MemoryStream backup = new();

        // Act
        await BuildWriter(_transactionsService, _accountService, documents)
            .WriteAsync(backup, new ExportBackup { IncludeDocuments = true }, CancellationToken);

        // Assert
        backup.Position = 0;
        using ZipArchive zip = new(backup, ZipArchiveMode.Read);
        const string path = "documents/till receipt.jpg";
        List<BackupDocument> listed = Read<List<BackupDocument>>(zip, "documents.json");

        using (Assert.Multiple())
        {
            await Assert.That(Bytes(zip, path)).IsEquivalentTo(TillContent);
            await Assert.That(listed.Single().File).IsEqualTo(path);
            await Assert.That(listed.Single().FileName).IsEqualTo("till receipt.jpg");
            await Assert.That(listed.Single().Kind).IsEqualTo(DocumentKind.Warranty);
            await Assert.That(listed.Single().TransactionId).IsEqualTo(Till.TransactionId);
            await Assert.That(listed.Single().Text).IsEqualTo("KITCHEN SHOP\nKettle 49.99");
            await Assert.That(Read<BackupManifest>(zip, "manifest.json").Files["documents.json"]).IsEqualTo(1);
        }
    }

    [Test]
    public async Task WriteAsync_WithDocumentsAndAPassword_EncryptsTheFiles()
    {
        // Arrange
        MemoryStream backup = new();

        // Act
        await BuildWriter(_transactionsService, _accountService, DocumentsWith(Till))
            .WriteAsync(backup, new ExportBackup
            {
                Password = Password, ConfirmPassword = Password, IncludeDocuments = true
            }, CancellationToken);

        // Assert
        backup.Position = 0;
        using ZipArchive zip = new(backup, ZipArchiveMode.Read);
        ZipArchiveEntry file = zip.GetEntry("documents/till receipt.jpg")!;
        ZipArchiveEntry listed = zip.GetEntry("documents.json")!;

        using (Assert.Multiple())
        {
            await Assert.That(file.EncryptionMethod).IsEqualTo(ZipEncryptionMethod.Aes256);
            await Assert.That(listed.EncryptionMethod).IsEqualTo(ZipEncryptionMethod.Aes256);
            await Assert.That(Bytes(zip, file.FullName, Password)).IsEquivalentTo(TillContent);
            await Assert.That(() => file.Open()).Throws<InvalidDataException>();
        }
    }

    [Test]
    public async Task WriteAsync_WithDocumentsOfTheSameName_NumbersTheLaterOnes()
    {
        // Arrange
        Document another = new()
        {
            Id = Guid.NewGuid(),
            TransactionId = Guid.NewGuid(),
            Kind = DocumentKind.Receipt,
            FileName = "Till Receipt.jpg",
            ContentType = "image/jpeg",
            Size = 6,
            AddedAt = Now
        };

        MemoryStream backup = new();

        // Act
        await BuildWriter(_transactionsService, _accountService, DocumentsWith(Till, another))
            .WriteAsync(backup, new ExportBackup { IncludeDocuments = true }, CancellationToken);

        // Assert
        backup.Position = 0;
        using ZipArchive zip = new(backup, ZipArchiveMode.Read);

        await Assert.That(Read<List<BackupDocument>>(zip, "documents.json").Select(static x => x.File))
            .IsEquivalentTo(["documents/till receipt.jpg", "documents/Till Receipt (2).jpg"],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task WriteAsync_WithDocuments_TakesTheDocumentsOfTheirOwnRenewalsOnly()
    {
        // Arrange
        Renewal own = new() { Id = Guid.NewGuid(), Name = "Car insurance", DocumentCount = 1 };
        Renewal shared = new() { Id = Guid.NewGuid(), Name = "Home insurance", DocumentCount = 1, SharedBy = "Sam" };
        IRenewalsService renewals = Substitute.For<IRenewalsService>();
        renewals.GetRenewalsAsync(Arg.Any<CancellationToken>()).Returns([own, shared]);

        Document schedule = new()
        {
            Id = Guid.NewGuid(),
            RenewalId = own.Id,
            Kind = DocumentKind.Other,
            FileName = "schedule.pdf",
            ContentType = "application/pdf",
            Size = 6,
            AddedAt = Now
        };

        IDocumentsService documents = DocumentsWith();
        documents.GetRenewalDocumentsAsync(own.Id, Arg.Any<CancellationToken>()).Returns([schedule]);
        MemoryStream backup = new();

        // Act
        await BuildWriter(_transactionsService, _accountService, documents, renewals: renewals)
            .WriteAsync(backup, new ExportBackup { IncludeDocuments = true }, CancellationToken);

        // Assert
        backup.Position = 0;
        using ZipArchive zip = new(backup, ZipArchiveMode.Read);

        using (Assert.Multiple())
        {
            await Assert.That(Read<List<BackupDocument>>(zip, "documents.json").Select(static x => x.RenewalId))
                .IsEquivalentTo([(Guid?)own.Id]);

            await Assert.That(Read<List<Renewal>>(zip, "renewals.json").Select(static x => x.Id))
                .IsEquivalentTo([own.Id]);

            await documents.DidNotReceive().GetRenewalDocumentsAsync(shared.Id, Arg.Any<CancellationToken>());
        }
    }

    /// <summary>
    /// Documents on one transaction, each file written as <see cref="TillContent"/>.
    /// </summary>
    private static IDocumentsService DocumentsWith(params Document[] kept)
    {
        IDocumentsService documents = Substitute.For<IDocumentsService>();

        documents.GetDocumentedTransactionsAsync(Arg.Any<CancellationToken>()).Returns(
        [
            new DocumentedTransaction
            {
                Transaction = TransactionCsvTests.Transaction("ELECTRICALS", -49.99m),
                Documents = [.. kept]
            }
        ]);

        documents.WriteDocumentFileAsync(Arg.Any<Guid>(), Arg.Any<Stream>(), Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<Stream>().WriteAsync(TillContent).AsTask());

        return documents;
    }

    /// <summary>
    /// A <see cref="BackupWriter"/> whose services have nothing, apart from those given.
    /// </summary>
    internal static BackupWriter BuildWriter(ITransactionsService? transactions = null,
        IAccountService? accounts = null, IDocumentsService? documents = null, IImportsService? imports = null,
        IRenewalsService? renewals = null, IEmergencyPackStore? pack = null, params IBackupSection[] sections)
    {
        if (pack is null)
        {
            pack = Substitute.For<IEmergencyPackStore>();
            pack.GetAsync(Arg.Any<CancellationToken>()).Returns(new EmergencyPack());
        }

        if (renewals is null)
        {
            renewals = Substitute.For<IRenewalsService>();
            renewals.GetRenewalsAsync(Arg.Any<CancellationToken>()).Returns([]);
        }

        if (imports is null)
        {
            imports = Substitute.For<IImportsService>();
            imports.GetImportsAsync(Arg.Any<CancellationToken>()).Returns([]);
        }

        if (documents is null)
        {
            documents = Substitute.For<IDocumentsService>();
            documents.GetDocumentedTransactionsAsync(Arg.Any<CancellationToken>()).Returns([]);
        }

        if (accounts is null)
        {
            accounts = Substitute.For<IAccountService>();

            accounts.GetAccountsAndMostRecentTransactionsAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
                .Returns(_ => AsyncEnumerable.Empty<AccountAndTransactions>());
        }

        if (transactions is null)
        {
            transactions = Substitute.For<ITransactionsService>();

            transactions.GetAllTransactionsAsync(Arg.Any<FilterTransactions>(), Arg.Any<CancellationToken>())
                .Returns(_ => AsyncEnumerable.Empty<Transaction>());
        }

        IBillsService bills = Substitute.For<IBillsService>();
        bills.GetBillsAsync(Arg.Any<CancellationToken>()).Returns(_ => AsyncEnumerable.Empty<Bill>());
        IBudgetsService budgets = Substitute.For<IBudgetsService>();
        budgets.GetBudgetsAsync(Arg.Any<CancellationToken>()).Returns(_ => AsyncEnumerable.Empty<Budget>());
        budgets.GetOneOffBudgetsAsync(Arg.Any<CancellationToken>()).Returns(_ => AsyncEnumerable.Empty<Budget>());
        budgets.GetMovesAsync(Arg.Any<CancellationToken>()).Returns(_ => AsyncEnumerable.Empty<BudgetMove>());
        IDebtsService debts = Substitute.For<IDebtsService>();
        debts.GetDebtsAsync(Arg.Any<CancellationToken>()).Returns(_ => AsyncEnumerable.Empty<Debt>());
        ISavingsGoalsService goals = Substitute.For<ISavingsGoalsService>();
        goals.GetSavingsGoalsAsync(Arg.Any<CancellationToken>()).Returns(_ => AsyncEnumerable.Empty<SavingsGoal>());
        IRulesService rules = Substitute.For<IRulesService>();
        rules.GetRulesAsync(Arg.Any<CancellationToken>()).Returns(_ => AsyncEnumerable.Empty<Rule>());
        IClassificationService tags = Substitute.For<IClassificationService>();

        tags.GetAllCustomClassificationsAsync(Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<Contracts.Classifications.Classification>());

        tags.GetTagGroupSplitAsync(Arg.Any<CancellationToken>())
            .Returns(new Contracts.Classifications.TagGroupSplit { Needs = 50, Wants = 30, Savings = 20 });

        IPlacesService places = Substitute.For<IPlacesService>();

        places.GetRenamedPlacesAsync(Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<Contracts.Places.RenamedPlace>());

        IMoneyOwedService owed = Substitute.For<IMoneyOwedService>();

        owed.GetOwedAsync(Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<Contracts.MoneyOwed.OwedMoney>());

        ISettleUpService settleUp = Substitute.For<ISettleUpService>();

        settleUp.GetPeopleAsync(Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<Contracts.SettleUp.SettleUpPerson>());

        ISavedViewsService savedViews = Substitute.For<ISavedViewsService>();
        savedViews.GetSavedViewsAsync(Arg.Any<CancellationToken>()).Returns([]);
        ICalendarService calendar = Substitute.For<ICalendarService>();
        calendar.GetEventsAsync(Arg.Any<CancellationToken>()).Returns(_ => AsyncEnumerable.Empty<CalendarEvent>());
        IHouseholdMemberService household = Substitute.For<IHouseholdMemberService>();

        household.GetHouseholdMembersAsync(Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<HouseholdMember>());

        IPayPeriodsService pay = Substitute.For<IPayPeriodsService>();
        pay.GetYourPayAsync(Arg.Any<CancellationToken>()).Returns((YourPay)null!);
        IPaydayAllocationService allocation = Substitute.For<IPaydayAllocationService>();
        allocation.GetAllocationAsync(Arg.Any<CancellationToken>()).Returns(new YourPaydayAllocation());
        INetWorthService netWorth = Substitute.For<INetWorthService>();
        netWorth.GetNetWorthAsync(Arg.Any<DateOnly?>(), Arg.Any<CancellationToken>()).Returns(new NetWorthHistory());

        netWorth.GetBalanceHistoriesAsync(Arg.Any<DateOnly?>(), Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<AccountBalanceHistory>());

        IAssetsService assets = Substitute.For<IAssetsService>();

        assets.GetAssetsAsync(Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<Contracts.Assets.Asset>());

        ITaxYearService taxYear = Substitute.For<ITaxYearService>();

        taxYear.GetTaxYearAsync(null, Arg.Any<CancellationToken>()).Returns(new TaxYearSummary
        {
            StartYear = 2026, Start = new DateOnly(2026, 4, 6), End = new DateOnly(2027, 4, 5), IsCurrent = true,
            IsaAllowance = 20_000m, IsaPaidIn = 0m, IsaAccounts = [], SavingsAllowance = 1_000m, InterestEarned = 0m,
            InterestAccounts = []
        });

        return new BackupWriter(accounts, transactions, bills, budgets, debts, goals, rules, tags, places,
            owed, settleUp, savedViews, calendar, household, pay, allocation, netWorth, assets, renewals, pack,
            taxYear, documents, imports, new FixedTimeProvider(Now), sections);
    }

    private async Task<ZipArchive> WriteAsync(string? password = null)
    {
        MemoryStream backup = new();

        await BuildWriter(_transactionsService, _accountService)
            .WriteAsync(backup, new ExportBackup { Password = password, ConfirmPassword = password },
                CancellationToken);

        backup.Position = 0;

        return new ZipArchive(backup, ZipArchiveMode.Read);
    }

    private static byte[] Bytes(ZipArchive zip, string name, string password)
    {
        using Stream entry = zip.GetEntry(name)!.Open(password);
        using MemoryStream copy = new();
        entry.CopyTo(copy);

        return copy.ToArray();
    }

    private static byte[] Bytes(ZipArchive zip, string name)
    {
        using Stream entry = zip.GetEntry(name)!.Open();
        using MemoryStream copy = new();
        entry.CopyTo(copy);

        return copy.ToArray();
    }

    private static string Text(ZipArchive zip, string name) =>
        System.Text.Encoding.UTF8.GetString(Bytes(zip, name));

    private static T Read<T>(ZipArchive zip, string name) =>
        JsonSerializer.Deserialize<T>(Bytes(zip, name), BackupJson)!;
}
