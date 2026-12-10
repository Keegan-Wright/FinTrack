using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.Documents;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;

namespace FinanceTracker.Tests.Unit.Domain.Documents;

[Category("Domain")]
public class DocumentTests
{
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46];
    private static readonly byte[] Pdf = "%PDF-1.7\n"u8.ToArray();

    [Test]
    public async Task Attach_Photo_KeepsWhatItIs()
    {
        // Arrange
        Guid userId = Guid.NewGuid();
        BankTransaction transaction = Transaction();

        // Act
        Document document = Document.Attach(userId, transaction, 0, DocumentKind.Receipt, "till-receipt.jpeg",
            Jpeg);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(document.UserId).IsEqualTo(userId);
            await Assert.That(document.TransactionId).IsEqualTo(transaction.Id);
            await Assert.That(document.Kind).IsEqualTo(DocumentKind.Receipt);
            await Assert.That(document.FileType).IsEqualTo(DocumentFileType.Jpeg);
            await Assert.That(document.Size).IsEqualTo(Jpeg.Length);
            await Assert.That(document.FileName).IsEqualTo("till-receipt.jpg");
        }
    }

    [Test]
    public async Task Attach_NameWithTheWrongExtension_TakesItsKindsOwn()
    {
        // Act, a PDF called a photo
        Document document = Document.Attach(Guid.NewGuid(), Transaction(), 0, DocumentKind.Receipt, "order.png", Pdf);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(document.FileType).IsEqualTo(DocumentFileType.Pdf);
            await Assert.That(document.FileName).IsEqualTo("order.pdf");
        }
    }

    [Test]
    [Arguments("../../etc/passwd.pdf", "passwd.pdf")]
    [Arguments(@"C:\Users\someone\Desktop\order.pdf", "order.pdf")]
    [Arguments("", "document.pdf")]
    [Arguments(null, "document.pdf")]
    [Arguments("   .pdf", "document.pdf")]
    public async Task Attach_Name_KeepsOnlyTheFilesOwn(string? fileName, string expected)
    {
        // Act
        Document document = Document.Attach(Guid.NewGuid(), Transaction(), 0, DocumentKind.Receipt, fileName, Pdf);

        // Assert
        await Assert.That(document.FileName).IsEqualTo(expected);
    }

    [Test]
    public async Task Attach_LongName_IsCutKeepingTheExtension()
    {
        // Act
        Document document = Document.Attach(Guid.NewGuid(), Transaction(), 0, DocumentKind.Receipt, new string('a', 500) + ".pdf", Pdf);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(document.FileName.Length).IsEqualTo(Document.MaxFileNameLength);
            await Assert.That(document.FileName).EndsWith(".pdf");
        }
    }

    [Test]
    public async Task Attach_Pending_Throws()
    {
        // Act & Assert
        await Assert.That(() => Document.Attach(Guid.NewGuid(), Transaction(pending: true), 0, DocumentKind.Receipt, "a.jpg", Jpeg))
            .Throws<DomainRuleException>()
            .WithMessageContaining("settled");
    }

    [Test]
    public async Task Attach_TransactionFull_Throws()
    {
        // Act & Assert
        await Assert.That(() =>
                Document.Attach(Guid.NewGuid(), Transaction(), DocumentFiles.MaxPerTransaction, DocumentKind.Receipt, "a.jpg", Jpeg))
            .Throws<DomainRuleException>()
            .WithMessageContaining("10 documents");
    }

    [Test]
    public async Task Attach_Empty_Throws()
    {
        // Act & Assert
        await Assert.That(() => Document.Attach(Guid.NewGuid(), Transaction(), 0, DocumentKind.Receipt, "a.jpg", []))
            .Throws<DomainRuleException>()
            .WithMessageContaining("empty");
    }

    [Test]
    public async Task Attach_TooBig_Throws()
    {
        // Arrange
        byte[] big = new byte[DocumentFiles.MaxSize + 1];
        Jpeg.CopyTo(big, 0);

        // Act & Assert
        await Assert.That(() => Document.Attach(Guid.NewGuid(), Transaction(), 0, DocumentKind.Receipt, "a.jpg", big))
            .Throws<DomainRuleException>()
            .WithMessageContaining("10 MB");
    }

    [Test]
    public async Task Attach_LargestAllowed_IsKept()
    {
        // Arrange
        byte[] largest = new byte[DocumentFiles.MaxSize];
        Jpeg.CopyTo(largest, 0);

        // Act
        Document document = Document.Attach(Guid.NewGuid(), Transaction(), 0, DocumentKind.Receipt, "a.jpg", largest);

        // Assert
        await Assert.That(document.Size).IsEqualTo(DocumentFiles.MaxSize);
    }

    [Test]
    public async Task Attach_NotADocumentsKind_Throws()
    {
        // Act & Assert, an executable called a photo
        await Assert.That(() => Document.Attach(Guid.NewGuid(), Transaction(), 0, DocumentKind.Receipt, "photo.jpg", "MZ\x90\0"u8.ToArray()))
            .Throws<DomainRuleException>()
            .WithMessageContaining("photo");
    }

    [Test]
    public async Task Attach_KindThatIsntOne_Throws()
    {
        // Act & Assert
        await Assert.That(() => Document.Attach(Guid.NewGuid(), Transaction(), 0, (DocumentKind)0, "a.pdf", Pdf))
            .Throws<DomainRuleException>();
    }

    [Test]
    public async Task ChangeKind_ToAnother_ChangesIt()
    {
        // Arrange
        Document document = Document.Attach(Guid.NewGuid(), Transaction(), 0, DocumentKind.Receipt, "a.pdf", Pdf);

        // Act
        bool changed = document.ChangeKind(DocumentKind.Warranty);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(changed).IsTrue();
            await Assert.That(document.Kind).IsEqualTo(DocumentKind.Warranty);
        }
    }

    [Test]
    public async Task ChangeKind_ToTheSame_ChangesNothing()
    {
        // Arrange
        Document document = Document.Attach(Guid.NewGuid(), Transaction(), 0, DocumentKind.Support, "a.pdf", Pdf);

        // Act & Assert
        await Assert.That(document.ChangeKind(DocumentKind.Support)).IsFalse();
    }

    [Test]
    public async Task ChangeKind_KindThatIsntOne_Throws()
    {
        // Arrange
        Document document = Document.Attach(Guid.NewGuid(), Transaction(), 0, DocumentKind.Receipt, "a.pdf", Pdf);

        // Act & Assert
        await Assert.That(() => document.ChangeKind((DocumentKind)99)).Throws<DomainRuleException>();
    }

    [Test]
    public async Task MoveTo_OtherTransaction_PointsAtIt()
    {
        // Arrange
        Document document = Document.Attach(Guid.NewGuid(), Transaction(), 0, DocumentKind.Receipt, "a.jpg", Jpeg);
        Guid otherId = Guid.NewGuid();

        // Act
        document.MoveTo(otherId);

        // Assert
        await Assert.That(document.TransactionId).IsEqualTo(otherId);
    }

    private static BankTransaction Transaction(bool pending = false) =>
        BankTransaction.Import(new BankAccount(Guid.NewGuid(), Guid.NewGuid(), "acc-1", "TRANSACTION", "Current", "GBP"),
            new TransactionDetails(Guid.NewGuid().ToString(), "SHOP", TransactionType.Debit, "PURCHASE", -49.99m,
                "GBP", new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc), pending, [], TransactionMetadata.None,
                false));
}
