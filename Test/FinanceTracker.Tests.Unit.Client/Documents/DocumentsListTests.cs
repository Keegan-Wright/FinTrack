using FinanceTracker.Client.Components.Documents;
using FinanceTracker.Contracts.Documents;
using FinanceTracker.Tests.Unit.Client.Transactions;

namespace FinanceTracker.Tests.Unit.Client.Documents;

public class DocumentsListTests
{
    private static readonly DateOnly Today = new(2026, 11, 4);

    [Test]
    public async Task Filter_ByKinds_KeepsThoseWithADocumentOfOneOfThem()
    {
        // Arrange
        DocumentedTransaction kettle = Documented("KETTLE", documents: [Kept("till.jpg", DocumentKind.Receipt)]);
        DocumentedTransaction sofa = Documented("SOFA", documents: [Kept("claim.pdf", DocumentKind.Warranty)]);
        DocumentedTransaction chat = Documented("LAPTOP", documents: [Kept("chat.pdf", DocumentKind.Other)]);
        DocumentedTransaction toaster = Documented("TOASTER", warrantyUntil: new DateOnly(2027, 1, 1));

        // Act
        List<DocumentedTransaction> shown = DocumentsList.Filter([kettle, sofa, chat, toaster],
            [DocumentKind.Warranty, DocumentKind.Other], null);

        // Assert
        await Assert.That(shown).IsEquivalentTo([sofa, chat]);
    }

    [Test]
    public async Task Filter_NoKind_KeepsEveryOne()
    {
        // Arrange
        DocumentedTransaction kettle = Documented("KETTLE", documents: [Kept("till.jpg", DocumentKind.Receipt)]);
        DocumentedTransaction toaster = Documented("TOASTER", warrantyUntil: new DateOnly(2027, 1, 1));

        // Act
        List<DocumentedTransaction> shown = DocumentsList.Filter([kettle, toaster], [], "  ");

        // Assert
        await Assert.That(shown).IsEquivalentTo([kettle, toaster]);
    }

    [Test]
    [Arguments("kettle")]
    [Arguments("TILL")]
    [Arguments("descaler")]
    public async Task Filter_Search_LooksInTheDescriptionFileNamesAndTextRead(string search)
    {
        // Arrange
        DocumentedTransaction kettle = Documented("KETTLE",
            documents: [Kept("till.jpg", DocumentKind.Receipt, text: "Kettle 39.99\nDescaler 10.00")]);

        DocumentedTransaction sofa = Documented("SOFA", documents: [Kept("claim.pdf", DocumentKind.Warranty)]);

        // Act
        List<DocumentedTransaction> shown = DocumentsList.Filter([kettle, sofa], [], search);

        // Assert
        await Assert.That(shown).IsEquivalentTo([kettle]);
    }

    [Test]
    public async Task StillCovered_EndingSoonestFirst_LeavingOutWhatsEnded()
    {
        // Arrange
        DocumentedTransaction warranty = Documented("SOFA", warrantyUntil: new DateOnly(2028, 1, 1));

        DocumentedTransaction returnable = Documented("KETTLE", returnBy: Today,
            warrantyUntil: new DateOnly(2027, 11, 4));

        DocumentedTransaction ended = Documented("TOASTER", returnBy: Today.AddDays(-1));

        // Act
        List<DocumentedTransaction> covered = DocumentsList.StillCovered([warranty, returnable, ended], Today);

        // Assert
        await Assert.That(covered).IsEquivalentTo([returnable, warranty],
            TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task Others_NewestFirst_LeavingOutWhatsCovered()
    {
        // Arrange
        DocumentedTransaction older = Documented("KETTLE", at: new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc));
        DocumentedTransaction newer = Documented("SOFA", at: new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc));
        DocumentedTransaction covered = Documented("TOASTER", warrantyUntil: new DateOnly(2028, 1, 1));

        // Act
        List<DocumentedTransaction> others = DocumentsList.Others([older, covered, newer], Today);

        // Assert
        await Assert.That(others).IsEquivalentTo([newer, older], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task CoverEnds_TheSoonestDayStillToCome()
    {
        // Arrange
        DocumentedTransaction documented = Documented("KETTLE", returnBy: Today.AddDays(-2),
            warrantyUntil: new DateOnly(2027, 11, 4));

        // Act & Assert
        await Assert.That(DocumentsList.CoverEnds(documented.Transaction, Today)).IsEqualTo(new DateOnly(2027, 11, 4));
    }

    internal static DocumentedTransaction Documented(string description, DateOnly? returnBy = null,
        DateOnly? warrantyUntil = null, List<Document>? documents = null, DateTime? at = null,
        bool isReadOnly = false)
    {
        documents ??= [];

        return new DocumentedTransaction
        {
            Transaction = TransactionListTests.Transaction(description, -49.99m, returnBy: returnBy,
                warrantyUntil: warrantyUntil, isReadOnly: isReadOnly,
                documentKinds: documents.Select(static x => x.Kind).ToList(), at: at),
            Documents = documents
        };
    }

    internal static Document Kept(string fileName, DocumentKind kind, bool canDelete = true,
        string? text = null) => new()
    {
        Id = Guid.NewGuid(),
        Kind = kind,
        FileName = fileName,
        ContentType = "image/jpeg",
        Size = 2048,
        AddedAt = new DateTime(2026, 10, 4, 12, 0, 0, DateTimeKind.Utc),
        Text = text,
        CanDelete = canDelete
    };
}
