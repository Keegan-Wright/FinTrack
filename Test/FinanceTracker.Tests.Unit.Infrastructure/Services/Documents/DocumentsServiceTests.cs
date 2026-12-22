using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Documents;
using FinanceTracker.Contracts.Sharing;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Common.Documents;
using FinanceTracker.Infrastructure.Common.Encryption;
using FinanceTracker.Infrastructure.Documents;
using FinanceTracker.Infrastructure.Notifications;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Infrastructure.Transactions;
using FinanceTracker.Tests.Unit.Infrastructure.Services.Sharing;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Fakers;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NotificationKind = FinanceTracker.Domain.Notifications.NotificationKind;
using Transaction = FinanceTracker.Contracts.Transactions.Transaction;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Documents;

/// <summary>
/// Photos and PDFs kept with transactions, kept encrypted in a folder. Sam shares their joint account with Alex,
/// who also has an account of their own.
/// </summary>
public class DocumentsServiceTests : InfrastructureTestBase
{
    private const string Alex = "alex";
    private const string Sam = "sam";
    private const string Jo = "jo";

    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01];
    private static readonly byte[] Pdf = "%PDF-1.7\nA document"u8.ToArray();

    private readonly FileEncryptionService _fileEncryption = new(TestEncryptionKeys.Keyring());
    private string _folder = null!;
    private DocumentFileStore _store = null!;
    private ServiceProvider _services = null!;
    private Guid _linkId;

    [Before(Test)]
    public async Task SeedAsync()
    {
        _folder = Path.Combine(Path.GetTempPath(), $"fintrack-documents-{Guid.NewGuid():N}");
        _store = new DocumentFileStore(new DocumentStorageSettings(_folder));

        List<(Guid UserId, NotificationKind Kind, string Title)> raised = [];
        ServiceCollection services = new();
        services.AddCurrentUser();
        services.AddScoped<INotifier>(sp => new RecordingNotifier(sp.GetRequiredService<ICurrentUser>(), raised));
        services.AddTransferMatching(DbContextFactory);
        _services = services.BuildServiceProvider();

        await Scenario.Do(s => s.UserScenario.WithUser("Alex", "Smith", "alex@example.test", Alex))
            .Do(s => s.UserScenario.WithUser("Sam", "Taylor", "sam@example.test", Sam))
            .Do(s => s.UserScenario.WithUser(Jo))
            .Do(s => s.BankConnectionScenario.WithConnection("alex-bank", Alex))
            .Do(s => s.BankAccountScenario.WithAccount("alex-current", "alex-bank"))
            .Do(s => s.TransactionScenario.WithTransaction("kettle", "alex-current", Details(-49.99m)))
            .Do(s => s.TransactionScenario.WithTransaction("toaster", "alex-current", Details(-30m)))
            .Do(s => s.TransactionScenario.WithTransaction("pending", "alex-current",
                Details(-12m) with { IsPending = true }))
            .Do(s => s.BankConnectionScenario.WithConnection("sam-bank", Sam))
            .Do(s => s.BankAccountScenario.WithAccount("sam-joint", "sam-bank"))
            .Do(s => s.TransactionScenario.WithTransaction("sofa", "sam-joint", Details(-600m)));

        InviteOutcome sent = await Sharing(Sam).InviteAsync(new InviteToShare { Who = Alex }, CancellationToken);
        await Sharing(Alex).AcceptAsync(sent.Link!.Id, CancellationToken);
        _linkId = sent.Link.Id;
    }

    [After(Test)]
    public async Task TearDownAsync()
    {
        await _services.DisposeAsync();

        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public async Task AddDocumentAsync_Photo_KeepsItEncryptedAndGivesItBack()
    {
        // Act
        Document added = await AddAsync(Alex, "kettle", "till.jpeg", Jpeg);
        byte[] stored = await _store.ReadAsync(added.Id, CancellationToken);
        byte[] read = await ReadFileAsync(Alex, added.Id);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(added.FileName).IsEqualTo("till.jpg");
            await Assert.That(added.Kind).IsEqualTo(DocumentKind.Receipt);
            await Assert.That(added.ContentType).IsEqualTo("image/jpeg");
            await Assert.That(added.Size).IsEqualTo(Jpeg.Length);
            await Assert.That(added.AddedBy).IsNull();
            await Assert.That(added.CanDelete).IsTrue();
            await Assert.That(stored.AsSpan().IndexOf(Jpeg.AsSpan()[..8])).IsEqualTo(-1);
            await Assert.That(read).IsEquivalentTo(Jpeg);
        }
    }

    [Test]
    public async Task AddDocumentAsync_Added_ShowsWhatItIsOnTheTransaction()
    {
        // Arrange
        await AddAsync(Alex, "kettle", "till.jpg", Jpeg);
        await AddAsync(Alex, "kettle", "claim.pdf", Pdf, DocumentKind.Warranty);

        // Act
        Transaction transaction = await Transactions(Alex).GetTransactionAsync(Transaction("kettle"),
            CancellationToken);

        Transaction listed = await Transactions(Alex).GetAllTransactionsAsync(new FilterTransactions(),
                CancellationToken)
            .SingleAsync(x => x.TransactionId == Transaction("kettle"), CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(transaction.DocumentKinds)
                .IsEquivalentTo([DocumentKind.Receipt, DocumentKind.Warranty],
                    TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That(listed.DocumentKinds)
                .IsEquivalentTo([DocumentKind.Receipt, DocumentKind.Warranty],
                    TUnit.Assertions.Enums.CollectionOrdering.Matching);
        }
    }

    [Test]
    public async Task GetDocumentedTransactionsAsync_ListsThoseWithDocumentsOrDates_WithTheirDocuments()
    {
        // Arrange
        Document till = await AddAsync(Alex, "kettle", "till.jpg", Jpeg);
        Document claim = await AddAsync(Alex, "kettle", "claim.pdf", Pdf, DocumentKind.Warranty);

        await Transactions(Alex).ChangePurchaseDatesAsync(Transaction("toaster"),
            new ChangePurchaseDates { WarrantyUntil = new DateOnly(2030, 1, 1) }, CancellationToken);

        // Act
        List<DocumentedTransaction> documented =
            await Documents(Alex).GetDocumentedTransactionsAsync(CancellationToken);

        // Assert
        DocumentedTransaction kettle = documented.Single(x => x.Transaction.TransactionId == Transaction("kettle"));
        DocumentedTransaction toaster = documented.Single(x => x.Transaction.TransactionId == Transaction("toaster"));

        using (Assert.Multiple())
        {
            await Assert.That(documented.Count).IsEqualTo(2);

            await Assert.That(kettle.Documents.Select(static x => x.Id))
                .IsEquivalentTo([till.Id, claim.Id], TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That(kettle.Documents.All(static x => x.CanDelete)).IsTrue();
            await Assert.That(toaster.Documents).IsEmpty();
            await Assert.That(toaster.Transaction.WarrantyUntil).IsEqualTo(new DateOnly(2030, 1, 1));
        }
    }

    [Test]
    public async Task GetDocumentedTransactionsAsync_SharedReadOnly_ShowsThemButNotAsDeletable()
    {
        // Arrange
        await ShareJointAsync(ShareMode.ReadOnly);
        await AddAsync(Sam, "sofa", "sofa.pdf", Pdf);

        // Act
        List<DocumentedTransaction> documented =
            await Documents(Alex).GetDocumentedTransactionsAsync(CancellationToken);

        // Assert
        Document seen = documented.Single().Documents.Single();

        using (Assert.Multiple())
        {
            await Assert.That(seen.CanDelete).IsFalse();
            await Assert.That(seen.AddedBy).IsEqualTo("Sam Taylor");
        }
    }

    [Test]
    public async Task GetDocumentedTransactionsAsync_JustMe_LeavesSharedAccountsOut()
    {
        // Arrange
        await ShareJointAsync(ShareMode.ReadOnly);
        await AddAsync(Sam, "sofa", "sofa.pdf", Pdf);
        await AddAsync(Alex, "kettle", "till.jpg", Jpeg);
        await Sharing(Alex).ChangeViewAsync(new ChangeSharingView { IncludeShared = false }, CancellationToken);

        // Act
        List<DocumentedTransaction> documented =
            await Documents(Alex).GetDocumentedTransactionsAsync(CancellationToken);

        // Assert
        await Assert.That(documented.Select(static x => x.Transaction.TransactionId))
            .IsEquivalentTo([Transaction("kettle")]);
    }

    [Test]
    public async Task GetDocumentedTransactionsAsync_SomeoneElses_AreLeftOut()
    {
        // Arrange
        await AddAsync(Alex, "kettle", "till.jpg", Jpeg);

        // Act & Assert
        await Assert.That(await Documents(Jo).GetDocumentedTransactionsAsync(CancellationToken)).IsEmpty();
    }

    [Test]
    public async Task AddDocumentAsync_NotADocumentsKind_ThrowsAndKeepsNothing()
    {
        // Act & Assert
        await Assert.ThrowsAsync<DomainRuleException>(() =>
            AddAsync(Alex, "kettle", "photo.jpg", "<svg onload=alert(1)>"u8.ToArray()));

        await Assert.That(_store.List()).IsEmpty();
        await Assert.That(await Documents(Alex).GetDocumentsAsync(Transaction("kettle"), CancellationToken)).IsEmpty();
    }

    [Test]
    public async Task AddDocumentAsync_TooBig_ThrowsBeforeReadingItAll()
    {
        // Arrange
        byte[] big = new byte[FileUploads.MaxSize + 1];
        Jpeg.CopyTo(big, 0);

        // Act & Assert
        await Assert.ThrowsAsync<DomainRuleException>(() => AddAsync(Alex, "kettle", "big.jpg", big));
        await Assert.That(_store.List()).IsEmpty();
    }

    [Test]
    public async Task AddDocumentAsync_OneMoreThanATransactionCanHave_Throws()
    {
        // Arrange
        for (int i = 0; i < Document.MaxPerTransaction; i++)
        {
            await AddAsync(Alex, "kettle", $"page-{i}.jpg", Jpeg);
        }

        // Act & Assert
        await Assert.ThrowsAsync<DomainRuleException>(() => AddAsync(Alex, "kettle", "one-more.jpg", Jpeg));
        await Assert.That(_store.List().Count).IsEqualTo(Document.MaxPerTransaction);
    }

    [Test]
    public async Task AddDocumentAsync_Pending_Throws()
    {
        // Act & Assert
        await Assert.ThrowsAsync<DomainRuleException>(() => AddAsync(Alex, "pending", "till.jpg", Jpeg));
    }

    [Test]
    public async Task AddDocumentAsync_SomeoneElsesTransaction_IsNotFound()
    {
        // Act & Assert
        await Assert.ThrowsAsync<NotFoundException>(() => AddAsync(Jo, "kettle", "till.jpg", Jpeg));
    }

    [Test]
    public async Task Documents_SomeoneElsesTransaction_AreNotFound()
    {
        // Arrange
        Document added = await AddAsync(Alex, "kettle", "till.jpg", Jpeg);

        // Act & Assert
        using (Assert.Multiple())
        {
            await Assert.ThrowsAsync<NotFoundException>(() =>
                Documents(Jo).GetDocumentsAsync(Transaction("kettle"), CancellationToken));

            await Assert.ThrowsAsync<NotFoundException>(() =>
                Documents(Jo).GetDocumentAsync(added.Id, CancellationToken));

            await Assert.ThrowsAsync<NotFoundException>(() => ReadFileAsync(Jo, added.Id));

            await Assert.ThrowsAsync<NotFoundException>(() =>
                Documents(Jo).DeleteDocumentAsync(added.Id, CancellationToken));
        }

        await Assert.That(_store.List()).Contains(added.Id);
    }

    [Test]
    public async Task ChangeDocumentKindAsync_Own_SavesWhatItIs()
    {
        // Arrange
        Document added = await AddAsync(Alex, "kettle", "chat.pdf", Pdf);

        // Act
        Document changed = await Documents(Alex).ChangeDocumentKindAsync(added.Id,
            new ChangeDocumentKind { Kind = DocumentKind.Support }, CancellationToken);

        List<Document> seen = await Documents(Alex).GetDocumentsAsync(Transaction("kettle"), CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(changed.Kind).IsEqualTo(DocumentKind.Support);
            await Assert.That(seen.Single().Kind).IsEqualTo(DocumentKind.Support);
        }
    }

    [Test]
    public async Task ChangeDocumentKindAsync_KindThatIsntOne_Throws()
    {
        // Arrange
        Document added = await AddAsync(Alex, "kettle", "chat.pdf", Pdf);

        // Act & Assert
        await Assert.ThrowsAsync<DomainRuleException>(() => Documents(Alex).ChangeDocumentKindAsync(added.Id,
            new ChangeDocumentKind { Kind = (DocumentKind)99 }, CancellationToken));
    }

    [Test]
    public async Task DeleteDocumentAsync_Own_TakesTheFileToo()
    {
        // Arrange
        Document added = await AddAsync(Alex, "kettle", "till.jpg", Jpeg);

        // Act
        await Documents(Alex).DeleteDocumentAsync(added.Id, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_store.List()).IsEmpty();

            await Assert.That(await Documents(Alex).GetDocumentsAsync(Transaction("kettle"), CancellationToken))
                .IsEmpty();
        }
    }

    [Test]
    public async Task SharedReadOnly_SeesDocumentsButCantAddOrDelete()
    {
        // Arrange
        await ShareJointAsync(ShareMode.ReadOnly);
        Document added = await AddAsync(Sam, "sofa", "sofa.pdf", Pdf);

        // Act
        List<Document> seen = await Documents(Alex).GetDocumentsAsync(Transaction("sofa"), CancellationToken);
        byte[] read = await ReadFileAsync(Alex, added.Id);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(seen.Single().AddedBy).IsEqualTo("Sam Taylor");
            await Assert.That(seen.Single().CanDelete).IsFalse();
            await Assert.That(read).IsEquivalentTo(Pdf);
            await Assert.ThrowsAsync<NotFoundException>(() => AddAsync(Alex, "sofa", "mine.jpg", Jpeg));

            await Assert.ThrowsAsync<NotFoundException>(() =>
                Documents(Alex).DeleteDocumentAsync(added.Id, CancellationToken));

            await Assert.ThrowsAsync<NotFoundException>(() => Documents(Alex).ChangeDocumentKindAsync(added.Id,
                new ChangeDocumentKind { Kind = DocumentKind.Other }, CancellationToken));
        }
    }

    [Test]
    public async Task SharedWithChanges_AddsOneTheOwnerSeesAsTheirs()
    {
        // Arrange
        await ShareJointAsync(ShareMode.AllowChanges);

        // Act
        Document added = await AddAsync(Alex, "sofa", "delivery.pdf", Pdf);
        List<Document> seenBySam = await Documents(Sam).GetDocumentsAsync(Transaction("sofa"), CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(seenBySam.Single().Id).IsEqualTo(added.Id);
            await Assert.That(seenBySam.Single().AddedBy).IsEqualTo("Alex Smith");
            await Assert.That(seenBySam.Single().CanDelete).IsTrue();
        }
    }

    [Test]
    public async Task DocumentFileKeyRotator_OlderKey_ReencryptsSoTheOldKeyCanGo()
    {
        // Arrange
        Document added = await AddAsync(Alex, "kettle", "till.jpg", Jpeg);
        FileEncryptionService rotated = new(TestEncryptionKeys.Keyring(currentKeyId: 2, 1, 2));
        DocumentFileKeyRotator rotator = new(_store, rotated, NullLogger<DocumentFileKeyRotator>.Instance);

        // Act
        int first = await rotator.RotateAsync(CancellationToken);
        int second = await rotator.RotateAsync(CancellationToken);

        // Assert
        byte[] stored = await _store.ReadAsync(added.Id, CancellationToken);
        FileEncryptionService onlyNewKey = new(TestEncryptionKeys.Keyring(currentKeyId: 2));

        using (Assert.Multiple())
        {
            await Assert.That(first).IsEqualTo(1);
            await Assert.That(second).IsEqualTo(0);
            await Assert.That(onlyNewKey.Decrypt(stored, added.Id)).IsEquivalentTo(Jpeg);
        }
    }

    [Test]
    public async Task ReceiptTextStore_Unread_ListsOnlyTheirOwnReceipts()
    {
        // Arrange
        Document till = await AddAsync(Alex, "kettle", "till.jpg", Jpeg);
        await AddAsync(Alex, "kettle", "claim.pdf", Pdf, DocumentKind.Warranty);
        await ShareJointAsync(ShareMode.ReadOnly);
        await AddAsync(Sam, "sofa", "sofa.pdf", Pdf);

        // Act
        List<UnreadReceipt> alex = await ReceiptTexts(Alex).GetUnreadReceiptsAsync(CancellationToken);
        List<UnreadReceipt> jo = await ReceiptTexts(Jo).GetUnreadReceiptsAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(alex).IsEquivalentTo([new UnreadReceipt(till.Id, "image/jpeg")]);
            await Assert.That(jo).IsEmpty();
        }
    }

    [Test]
    public async Task ReceiptTextStore_TextSaved_ShowsOnTheDocumentAndIsntReadAgain()
    {
        // Arrange
        Document till = await AddAsync(Alex, "kettle", "till.jpg", Jpeg);
        byte[]? file = await ReceiptTexts(Alex).ReadFileAsync(till.Id, CancellationToken);

        // Act
        await ReceiptTexts(Alex).SaveTextAsync(till.Id, "  KITCHEN SHOP\nKettle 49.99\n  ", CancellationToken);

        // Assert
        Document shown = await Documents(Alex).GetDocumentAsync(till.Id, CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(file).IsEquivalentTo(Jpeg);
            await Assert.That(shown.Text).IsEqualTo("KITCHEN SHOP\nKettle 49.99");
            await Assert.That(await ReceiptTexts(Alex).GetUnreadReceiptsAsync(CancellationToken)).IsEmpty();
            await Assert.That(await ReceiptTexts(Alex).ReadFileAsync(till.Id, CancellationToken)).IsNull();
        }
    }

    [Test]
    public async Task ReceiptTextStore_NothingRead_IsntReadAgain()
    {
        // Arrange
        Document till = await AddAsync(Alex, "kettle", "till.jpg", Jpeg);

        // Act
        await ReceiptTexts(Alex).SaveTextAsync(till.Id, null, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That((await Documents(Alex).GetDocumentAsync(till.Id, CancellationToken)).Text).IsNull();
            await Assert.That(await ReceiptTexts(Alex).GetUnreadReceiptsAsync(CancellationToken)).IsEmpty();
        }
    }

    [Test]
    public async Task ReceiptTextStore_SomeoneElsesReceipt_IsLeftAlone()
    {
        // Arrange
        Document till = await AddAsync(Alex, "kettle", "till.jpg", Jpeg);

        // Act
        byte[]? file = await ReceiptTexts(Jo).ReadFileAsync(till.Id, CancellationToken);
        await ReceiptTexts(Jo).SaveTextAsync(till.Id, "Not theirs", CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(file).IsNull();
            await Assert.That((await Documents(Alex).GetDocumentAsync(till.Id, CancellationToken)).Text).IsNull();
        }
    }

    [Test]
    public async Task Search_TextReadFromAReceipt_FindsItsTransactionForAnyoneWhoSeesIt()
    {
        // Arrange
        await ShareJointAsync(ShareMode.ReadOnly);
        Document receipt = await AddAsync(Sam, "sofa", "sofa.pdf", Pdf);
        await ReceiptTexts(Sam).SaveTextAsync(receipt.Id, "Corner sofa, velvet, 600.00", CancellationToken);

        // Act
        List<Transaction> sam = await Transactions(Sam)
            .GetAllTransactionsAsync(new FilterTransactions { SearchTerm = "VELVET" }, CancellationToken)
            .ToListAsync(CancellationToken);

        List<Transaction> alex = await Transactions(Alex)
            .GetAllTransactionsAsync(new FilterTransactions { SearchTerm = "velvet" }, CancellationToken)
            .ToListAsync(CancellationToken);

        List<Transaction> jo = await Transactions(Jo)
            .GetAllTransactionsAsync(new FilterTransactions { SearchTerm = "velvet" }, CancellationToken)
            .ToListAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(sam.Select(static x => x.TransactionId)).IsEquivalentTo([Transaction("sofa")]);
            await Assert.That(alex.Select(static x => x.TransactionId)).IsEquivalentTo([Transaction("sofa")]);
            await Assert.That(jo).IsEmpty();
        }
    }

    private async Task<Document> AddAsync(string username, string transaction, string fileName, byte[] content,
        DocumentKind kind = DocumentKind.Receipt)
    {
        using MemoryStream stream = new(content);

        return await Documents(username).AddDocumentAsync(Transaction(transaction), kind, fileName, stream,
            CancellationToken);
    }

    private async Task<byte[]> ReadFileAsync(string username, Guid documentId)
    {
        using MemoryStream destination = new();
        await Documents(username).WriteDocumentFileAsync(documentId, destination, CancellationToken);

        return destination.ToArray();
    }

    private Task<LinkShares> ShareJointAsync(ShareMode mode) =>
        Sharing(Sam).ChangeAccountSharesAsync(_linkId, new ChangeAccountShares
        {
            Accounts = [new AccountShareChoice { AccountId = Scenario.AccountMappings["sam-joint"], Mode = mode }]
        }, CancellationToken);

    private static TransactionDetails Details(decimal amount) =>
        new TransactionDetailsFaker().Generate() with
        {
            Amount = amount,
            Description = "SHOP",
            Type = amount < 0 ? TransactionType.Debit : TransactionType.Credit,
            Currency = "GBP",
            OccurredAt = DateTime.UtcNow.AddDays(-2),
            IsPending = false,
            LabelledAsTransfer = false,
            Metadata = TransactionMetadata.None
        };

    private Guid Transaction(string name) => Scenario.TransactionMappings[name];

    private DocumentsService Documents(string username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<DocumentsService>.Instance,
            new AccountScope(CurrentUserFor(username)), _fileEncryption, _store, TimeProvider.System);

    private ReceiptTextStore ReceiptTexts(string username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<ReceiptTextStore>.Instance,
            new AccountScope(CurrentUserFor(username)), _fileEncryption, _store, TimeProvider.System);

    private TransactionsService Transactions(string username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<TransactionsService>.Instance, TimeProvider.System,
            new AccountScope(CurrentUserFor(username)));

    private SharingService Sharing(string username) =>
        SharingTestServices.Build(CurrentUserFor(username), DbContextFactory,
            _services.GetRequiredService<IServiceScopeFactory>());
}
