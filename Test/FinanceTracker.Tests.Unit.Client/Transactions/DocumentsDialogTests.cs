using AngleSharp.Dom;
using Bunit;
using FinanceTracker.Client.Components.Transactions;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Documents;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Document = FinanceTracker.Contracts.Documents.Document;

namespace FinanceTracker.Tests.Unit.Client.Transactions;

public class DocumentsDialogTests : ComponentTestBase
{
    private static readonly Guid TransactionId = Guid.NewGuid();
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0];

    private readonly IDocumentsService _documents = Substitute.For<IDocumentsService>();
    private IRenderedComponent<MudDialogProvider> _dialogs = null!;
    private IRenderedComponent<MudPopoverProvider> _popovers = null!;
    private int _changes;

    public DocumentsDialogTests()
    {
        Services.AddSingleton(_documents);

        _documents.WriteDocumentFileAsync(Arg.Any<Guid>(), Arg.Any<Stream>(), Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<Stream>().WriteAsync(Jpeg).AsTask());

        JSInterop.Setup<string>("ftCreateObjectUrl", _ => true).SetResult("blob:document-photo");
    }

    [Test]
    public async Task Opened_ListsThemWithAPhotoShownSmallAndAPdfAsAnIcon()
    {
        // Arrange
        using CultureScope culture = new();
        Documents(Photo("till.jpg"), Pdf("order.pdf", addedBy: "Sam Taylor"));

        // Act
        await OpenAsync(Transaction());

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_dialogs.Markup).Contains("till.jpg");
            await Assert.That(_dialogs.Markup).Contains("820 KB, added 4 Oct 2026");
            await Assert.That(_dialogs.Markup).Contains("1.2 MB, added 4 Oct 2026 by Sam Taylor");

            await Assert.That(_dialogs.FindAll("img").Select(static x => x.GetAttribute("src") ?? string.Empty))
                .IsEquivalentTo(["blob:document-photo"]);

            await Assert.That(_dialogs.Markup).Contains("A photo or PDF up to 10 MB");
        }
    }

    [Test]
    public async Task Opened_ReceiptWithTextRead_ShowsWhatItSaysUnderIt()
    {
        // Arrange
        Documents(Photo("till.jpg", text: "CORNER SHOP\nMilk 1.20"), Pdf("order.pdf"));

        // Act
        await OpenAsync(Transaction());

        // Assert
        IElement read = _dialogs.Find("details.ft-document__read");

        using (Assert.Multiple())
        {
            await Assert.That(_dialogs.FindAll("details").Count).IsEqualTo(1);
            await Assert.That(read.QuerySelector("summary")!.TextContent).IsEqualTo("What it says");
            await Assert.That(read.QuerySelector("p")!.TextContent).IsEqualTo("CORNER SHOP\nMilk 1.20");
        }
    }

    [Test]
    public async Task Opened_NoneYet_SaysSo()
    {
        // Arrange
        Documents();

        // Act
        await OpenAsync(Transaction());

        // Assert
        await Assert.That(_dialogs.Markup).Contains("No documents yet.");
    }

    [Test]
    public async Task PhotoTapped_ShowsItWhole_AndSmallAgainOnASecondTap()
    {
        // Arrange
        Documents(Photo("till.jpg"));
        await OpenAsync(Transaction());

        // Act
        Button("Show till.jpg whole").Click();
        int shownWhole = _dialogs.FindAll("img").Count;
        Button("Show till.jpg small").Click();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(shownWhole).IsEqualTo(2);
            await Assert.That(_dialogs.FindAll("img").Count).IsEqualTo(1);
        }
    }

    [Test]
    public async Task FilePicked_AddsItAndSaysTheTransactionChanged()
    {
        // Arrange
        Documents();

        _documents.AddDocumentAsync(TransactionId, DocumentKind.Receipt, "till.jpg", Arg.Any<Stream>(),
                Arg.Any<CancellationToken>())
            .Returns(Photo("till.jpg"));

        await OpenAsync(Transaction());

        // Act
        Pick(InputFileContent.CreateFromBinary(Jpeg, "till.jpg", contentType: "image/jpeg"));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_dialogs.Markup).Contains("till.jpg");
            await Assert.That(_dialogs.Markup).DoesNotContain("No documents yet.");
            await Assert.That(_changes).IsEqualTo(1);
        }
    }

    [Test]
    public async Task FilePicked_AfterSayingWhatItIs_AddsItAsThat()
    {
        // Arrange
        Documents();

        _documents.AddDocumentAsync(TransactionId, DocumentKind.Warranty, "claim.jpg", Arg.Any<Stream>(),
                Arg.Any<CancellationToken>())
            .Returns(Photo("claim.jpg", kind: DocumentKind.Warranty));

        await OpenAsync(Transaction());

        // Act
        await _dialogs.Find(".mud-select .mud-input-control-input-container").MouseDownAsync(new());

        await _popovers.WaitForElements(".mud-popover-open .mud-list-item")
            .Single(static x => x.TextContent.Trim() == "Warranty")
            .ClickAsync(new());

        Pick(InputFileContent.CreateFromBinary(Jpeg, "claim.jpg", contentType: "image/jpeg"));

        // Assert
        using (Assert.Multiple())
        {
            await _documents.Received(1).AddDocumentAsync(TransactionId, DocumentKind.Warranty, "claim.jpg",
                Arg.Any<Stream>(), Arg.Any<CancellationToken>());

            await Assert.That(_dialogs.Markup).Contains("Warranty, 820 KB");
        }
    }

    [Test]
    public async Task MarkedAsSomethingElse_SavesIt_AndSaysTheTransactionChanged()
    {
        // Arrange
        Document photo = Photo("till.jpg");
        Documents(photo);

        _documents.ChangeDocumentKindAsync(photo.Id,
                Arg.Is<ChangeDocumentKind>(static x => x.Kind == DocumentKind.Support), Arg.Any<CancellationToken>())
            .Returns(Photo("till.jpg", kind: DocumentKind.Support));

        await OpenAsync(Transaction());

        // Act
        await RowMenu.ChooseAsync(_dialogs, _popovers, "till.jpg", "Mark as support");

        // Assert
        _dialogs.WaitForState(() => _dialogs.Markup.Contains("Support, 820 KB", StringComparison.Ordinal));
        await Assert.That(_changes).IsEqualTo(1);
    }

    [Test]
    public async Task Menu_OffersEveryKindButTheOneItIs()
    {
        // Arrange
        Documents(Photo("till.jpg"));
        await OpenAsync(Transaction());

        // Act
        IReadOnlyList<(string Text, bool Disabled)> items = await RowMenu.ItemsAsync(_dialogs, _popovers, "till.jpg");

        // Assert
        await Assert.That(items.Select(static x => x.Text))
            .IsEquivalentTo(["Mark as warranty", "Mark as support", "Mark as other", "Delete"],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task FilePicked_TooBig_IsntSent()
    {
        // Arrange
        Documents();
        await OpenAsync(Transaction());

        // Act
        Pick(InputFileContent.CreateFromBinary(new byte[FileUploads.MaxSize + 1], "huge.jpg",
            contentType: "image/jpeg"));

        // Assert
        using (Assert.Multiple())
        {
            await _documents.DidNotReceive().AddDocumentAsync(Arg.Any<Guid>(), Arg.Any<DocumentKind>(),
                Arg.Any<string>(), Arg.Any<Stream>(), Arg.Any<CancellationToken>());

            await Assert.That(_changes).IsEqualTo(0);
        }
    }

    [Test]
    public async Task FilePicked_Refused_KeepsTheListAsItWas()
    {
        // Arrange
        Documents();

        _documents.AddDocumentAsync(Arg.Any<Guid>(), Arg.Any<DocumentKind>(), Arg.Any<string>(), Arg.Any<Stream>(),
                Arg.Any<CancellationToken>())
            .ThrowsAsync(new RuleBrokenException("A document can be a photo (JPEG, PNG, WebP or HEIC) or a PDF."));

        await OpenAsync(Transaction());

        // Act
        Pick(InputFileContent.CreateFromText("not a photo", "notes.txt", contentType: "text/plain"));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_dialogs.Markup).Contains("No documents yet.");
            await Assert.That(_changes).IsEqualTo(0);
        }
    }

    [Test]
    public async Task Full_OffersNoMoreAdding_AndSaysWhy()
    {
        // Arrange
        Documents([.. Enumerable.Range(1, Document.MaxPerTransaction).Select(static x => Photo($"page-{x}.jpg"))]);

        // Act
        await OpenAsync(Transaction());

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_dialogs.FindAll("button").Any(static x => x.TextContent.Trim() == "Choose a file"))
                .IsFalse();

            await Assert.That(_dialogs.Markup).Contains("Delete one to add another.");
        }
    }

    [Test]
    public async Task Opened_AddingIsItsOwnPart_ApartFromTheList()
    {
        // Arrange
        Documents(Photo("till.jpg"));

        // Act
        await OpenAsync(Transaction());

        // Assert
        AngleSharp.Dom.IElement add = _dialogs.Find("section[aria-label='Add a document']");

        using (Assert.Multiple())
        {
            await Assert.That(add.TextContent).Contains("What it is").And.Contains("Choose a file");
            await Assert.That(_dialogs.Find(".ft-documents").TextContent).DoesNotContain("What it is");
        }
    }

    [Test]
    public async Task ReadOnly_CanLookAndDownload_ButNotAddOrDelete()
    {
        // Arrange
        Documents(Photo("till.jpg", canDelete: false));

        // Act
        await OpenAsync(Transaction(isReadOnly: true));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_dialogs.FindAll("button").Any(static x => x.TextContent.Trim() == "Choose a file"))
                .IsFalse();

            await Assert.That(_dialogs.FindAll("button[aria-label='Actions for till.jpg']")).IsEmpty();
            await Assert.That(_dialogs.FindAll("button[aria-label='Download till.jpg']")).IsNotEmpty();
        }
    }

    [Test]
    public async Task DeleteConfirmed_TakesItAway()
    {
        // Arrange
        Document photo = Photo("till.jpg");
        Documents(photo);
        await OpenAsync(Transaction());

        // Act
        Task deleting = await RowMenu.StartAsync(_dialogs, _popovers, "till.jpg", "Delete");
        _dialogs.WaitForState(() => _dialogs.Markup.Contains("Delete till.jpg?", StringComparison.Ordinal));

        // The message box's, as the documents dialog has actions of its own
        await _dialogs.FindAll(".mud-dialog-actions button").Single(static x => x.TextContent.Trim() == "Delete")
            .ClickAsync(new());

        await deleting;

        // Assert
        _dialogs.WaitForState(() => _dialogs.Markup.Contains("No documents yet.", StringComparison.Ordinal));

        using (Assert.Multiple())
        {
            await _documents.Received(1).DeleteDocumentAsync(photo.Id, Arg.Any<CancellationToken>());
            await Assert.That(_changes).IsEqualTo(1);
        }
    }

    [Test]
    public async Task DownloadClicked_SavesItUnderItsName()
    {
        // Arrange
        Documents(Pdf("order.pdf"));
        await OpenAsync(Transaction());

        // Act
        Button("Download order.pdf").Click();

        // Assert
        _dialogs.WaitForState(() => JSInterop.Invocations.Any(static x => x.Identifier == "ftDownloadFile"));
        JSRuntimeInvocation saved = JSInterop.Invocations["ftDownloadFile"].Single();

        using (Assert.Multiple())
        {
            await Assert.That(saved.Arguments[0]).IsEqualTo("order.pdf");
            await Assert.That(saved.Arguments[1]).IsEqualTo("application/pdf");
        }
    }

    private void Documents(params Document[] documents) =>
        _documents.GetDocumentsAsync(TransactionId, Arg.Any<CancellationToken>()).Returns([.. documents]);

    private static Document Photo(string name, bool canDelete = true,
        DocumentKind kind = DocumentKind.Receipt, string? text = null) => new()
        {
            Id = Guid.NewGuid(),
            TransactionId = TransactionId,
            Kind = kind,
            FileName = name,
            ContentType = "image/jpeg",
            Size = 820 * 1024,
            AddedAt = new DateTime(2026, 10, 4, 12, 0, 0, DateTimeKind.Utc),
            Text = text,
            CanDelete = canDelete
        };

    private static Document Pdf(string name, string? addedBy = null) => new()
    {
        Id = Guid.NewGuid(),
        TransactionId = TransactionId,
        Kind = DocumentKind.Receipt,
        FileName = name,
        ContentType = "application/pdf",
        Size = 1_258_291,
        AddedAt = new DateTime(2026, 10, 4, 12, 0, 0, DateTimeKind.Utc),
        AddedBy = addedBy,
        CanDelete = true
    };

    private static Transaction Transaction(bool isReadOnly = false) =>
        TransactionListTests.Transaction("ELECTRICALS", -49.99m, id: TransactionId, isReadOnly: isReadOnly);

    private async Task OpenAsync(Transaction transaction)
    {
        _popovers = Render<MudPopoverProvider>();
        _dialogs = Render<MudDialogProvider>();
        IDialogService dialogService = Services.GetRequiredService<IDialogService>();
        DialogParameters<DocumentsDialog> parameters = new()
        {
            { x => x.Transaction, transaction },
            { x => x.OnChanged, Microsoft.AspNetCore.Components.EventCallback.Factory.Create(this, () => _changes++) }
        };
        await _dialogs.InvokeAsync(() => dialogService.ShowAsync<DocumentsDialog>(null, parameters));
        _dialogs.WaitForState(() => !_dialogs.Markup.Contains("Getting them", StringComparison.Ordinal));
    }

    private void Pick(InputFileContent file)
    {
        _dialogs.FindComponent<InputFile>().UploadFiles(file);
        _dialogs.WaitForState(() => !_dialogs.Markup.Contains("Adding it", StringComparison.Ordinal));
    }

    private IElement Button(string label) => _dialogs.Find($"button[aria-label='{label}']");
}
