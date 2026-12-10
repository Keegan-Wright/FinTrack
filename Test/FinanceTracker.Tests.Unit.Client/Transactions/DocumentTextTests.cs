using FinanceTracker.Client.Components.Transactions;
using FinanceTracker.Contracts.Documents;

namespace FinanceTracker.Tests.Unit.Client.Transactions;

public class DocumentTextTests
{
    [Test]
    [Arguments(200L, "1 KB")]
    [Arguments(839_680L, "820 KB")]
    [Arguments(1_258_291L, "1.2 MB")]
    [Arguments(10_485_760L, "10 MB")]
    public async Task Size_ReadsAsKilobytesOrMegabytes(long bytes, string expected)
    {
        // Arrange
        using CultureScope culture = new();

        // Act & Assert
        await Assert.That(DocumentText.Size(bytes)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(0, "Add a document")]
    [Arguments(3, "Documents (3)")]
    public async Task ActionLabel_SaysWhetherThereAreAny(int count, string expected)
    {
        // Act & Assert
        await Assert.That(DocumentText.ActionLabel(
                TransactionListTests.Transaction("ELECTRICALS", -49.99m, documentCount: count)))
            .IsEqualTo(expected);
    }

    [Test]
    [Arguments(false, false, 0, true)]
    [Arguments(true, false, 0, false)]
    [Arguments(false, true, 0, false)]
    [Arguments(false, true, 1, true)]
    public async Task Offered_SettledAndChangeable_OrWithSomeToSee(bool pending, bool readOnly, int count,
        bool expected)
    {
        // Act & Assert
        await Assert.That(DocumentText.Offered(TransactionListTests.Transaction("ELECTRICALS", -49.99m,
                pending: pending, isReadOnly: readOnly, documentCount: count)))
            .IsEqualTo(expected);
    }

    [Test]
    [Arguments("image/jpeg", true)]
    [Arguments("image/png", true)]
    [Arguments("image/webp", true)]
    [Arguments("image/heic", false)]
    [Arguments("application/pdf", false)]
    public async Task Previewable_OnlyWhatEveryBrowserShows(string contentType, bool expected)
    {
        // Arrange
        Document document = new() { FileName = "a", ContentType = contentType };

        // Act & Assert
        await Assert.That(DocumentText.Previewable(document)).IsEqualTo(expected);
    }

    [Test]
    public async Task Chip_NamesEachKindOnce_InTheirOrder()
    {
        // Act
        string chip = DocumentText.Chip([DocumentKind.Other, DocumentKind.Receipt, DocumentKind.Support,
            DocumentKind.Receipt]);

        // Assert
        await Assert.That(chip).IsEqualTo("Receipt, support, other");
    }

    [Test]
    [Arguments(DocumentKind.Receipt, "Mark as receipt")]
    [Arguments(DocumentKind.Warranty, "Mark as warranty")]
    [Arguments(DocumentKind.Support, "Mark as support")]
    [Arguments(DocumentKind.Other, "Mark as other")]
    public async Task MarkAs_NamesTheKind(DocumentKind kind, string expected)
    {
        // Act & Assert
        await Assert.That(DocumentText.MarkAs(kind)).IsEqualTo(expected);
    }

    [Test]
    public async Task Details_StartsWithWhatItIs()
    {
        // Arrange
        using CultureScope culture = new();
        Document document = new()
        {
            FileName = "claim.pdf",
            ContentType = "application/pdf",
            Kind = DocumentKind.Warranty,
            Size = 2048,
            AddedAt = new DateTime(2026, 10, 4, 12, 0, 0, DateTimeKind.Utc)
        };

        // Act & Assert
        await Assert.That(DocumentText.Details(document)).IsEqualTo("Warranty, 2 KB, added 4 Oct 2026");
    }
}
