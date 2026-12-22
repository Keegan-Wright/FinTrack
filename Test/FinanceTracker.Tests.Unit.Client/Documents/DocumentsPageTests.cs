using Bunit;
using FinanceTracker.Client.Common;
using FinanceTracker.Contracts.Documents;
using FinanceTracker.Contracts.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NSubstitute;
using DocumentsPage = FinanceTracker.Client.Pages.Money.Documents;

namespace FinanceTracker.Tests.Unit.Client.Documents;

public class DocumentsPageTests : ComponentTestBase
{
    private static readonly DateTime Now = new(2026, 11, 4, 12, 0, 0, DateTimeKind.Utc);

    private readonly IDocumentsService _documentsService = Substitute.For<IDocumentsService>();
    private readonly ITransactionsService _transactionsService = Substitute.For<ITransactionsService>();
    private readonly ApplicationState _applicationState = new();

    public DocumentsPageTests()
    {
        Services.AddSingleton(_documentsService);
        IRenewalsService renewals = Substitute.For<IRenewalsService>();
        renewals.GetRenewalsAsync(Arg.Any<CancellationToken>()).Returns([]);
        Services.AddSingleton(renewals);
        Services.AddSingleton(_transactionsService);
        Services.AddSingleton<TimeProvider>(new FixedTimeProvider(Now));
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        JSInterop.Setup<string>("ftCreateObjectUrl", _ => true).SetResult("blob:document-photo");
    }

    [Test]
    public async Task Render_Nothing_SaysHowToStart()
    {
        // Arrange
        Show();

        // Act
        IRenderedComponent<DocumentsPage> cut = RenderPage();

        // Assert
        cut.WaitForState(() => cut.Markup.Contains("Nothing kept yet", StringComparison.Ordinal));
        await Assert.That(cut.Markup).Contains("Add a document or Add return or warranty");
    }

    [Test]
    public async Task Render_StillCoveredFirst_ThenEverythingElse()
    {
        // Arrange
        using CultureScope culture = new();

        Show(DocumentsListTests.Documented("OLD KETTLE",
                documents: [DocumentsListTests.Kept("till.jpg", DocumentKind.Receipt)]),
            DocumentsListTests.Documented("SOFA", warrantyUntil: new DateOnly(2028, 1, 1)));

        // Act
        IRenderedComponent<DocumentsPage> cut = RenderPage();

        // Assert
        cut.WaitForState(() => cut.Markup.Contains("Still covered", StringComparison.Ordinal));
        List<string> sections = cut.FindAll(".ft-list").Select(static x => x.TextContent).ToList();

        using (Assert.Multiple())
        {
            await Assert.That(sections[0]).Contains("SOFA").And.Contains("Warranty to");
            await Assert.That(sections[1]).Contains("OLD KETTLE").And.Contains("till.jpg");
            await Assert.That(cut.Markup).Contains("Everything else");
        }
    }

    [Test]
    public async Task KindsChosen_ShowOnlyThoseWithOneOfThem()
    {
        // Arrange
        Show(DocumentsListTests.Documented("KETTLE",
                documents: [DocumentsListTests.Kept("till.jpg", DocumentKind.Receipt)]),
            DocumentsListTests.Documented("SOFA",
                documents: [DocumentsListTests.Kept("claim.pdf", DocumentKind.Warranty)]),
            DocumentsListTests.Documented("LAPTOP",
                documents: [DocumentsListTests.Kept("chat.pdf", DocumentKind.Other)]));

        IRenderedComponent<DocumentsPage> cut = RenderPage();
        cut.WaitForState(() => cut.Markup.Contains("KETTLE", StringComparison.Ordinal));

        // Act
        await KindChip(cut, "Warranty").ClickAsync(new());
        await KindChip(cut, "Other").ClickAsync(new());

        // Assert
        cut.WaitForState(() => !cut.Markup.Contains("KETTLE", StringComparison.Ordinal));

        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("SOFA");
            await Assert.That(cut.Markup).Contains("LAPTOP");
        }
    }

    [Test]
    public async Task KindChosenAgain_ShowsEveryKindOnceNoneAreLeft()
    {
        // Arrange
        Show(DocumentsListTests.Documented("KETTLE",
                documents: [DocumentsListTests.Kept("till.jpg", DocumentKind.Receipt)]),
            DocumentsListTests.Documented("SOFA",
                documents: [DocumentsListTests.Kept("claim.pdf", DocumentKind.Warranty)]));

        IRenderedComponent<DocumentsPage> cut = RenderPage();
        cut.WaitForState(() => cut.Markup.Contains("KETTLE", StringComparison.Ordinal));
        await KindChip(cut, "Warranty").ClickAsync(new());
        cut.WaitForState(() => !cut.Markup.Contains("KETTLE", StringComparison.Ordinal));

        // Act
        await KindChip(cut, "Warranty").ClickAsync(new());

        // Assert
        cut.WaitForState(() => cut.Markup.Contains("KETTLE", StringComparison.Ordinal));
        await Assert.That(cut.Markup).Contains("SOFA");
    }

    [Test]
    public async Task Search_NothingMatches_SaysSo()
    {
        // Arrange
        Show(DocumentsListTests.Documented("KETTLE",
            documents: [DocumentsListTests.Kept("till.jpg", DocumentKind.Receipt)]));

        IRenderedComponent<DocumentsPage> cut = RenderPage();
        cut.WaitForState(() => cut.Markup.Contains("KETTLE", StringComparison.Ordinal));

        // Act
        await cut.Find("input[placeholder='Search documents']").InputAsync(new() { Value = "sofa" });

        // Assert
        cut.WaitForState(() => cut.Markup.Contains("Nothing matches.", StringComparison.Ordinal));
        await Assert.That(cut.Markup).DoesNotContain("KETTLE");
    }

    [Test]
    public async Task DocumentsButton_OpensThemAndReadsTheListAgainAfterAChange()
    {
        // Arrange
        DocumentedTransaction kettle = DocumentsListTests.Documented("KETTLE",
            documents: [DocumentsListTests.Kept("till.jpg", DocumentKind.Receipt)]);

        Show(kettle);

        _documentsService.GetDocumentsAsync(kettle.Transaction.TransactionId, Arg.Any<CancellationToken>())
            .Returns(kettle.Documents);

        _documentsService.ChangeDocumentKindAsync(kettle.Documents[0].Id, Arg.Any<ChangeDocumentKind>(),
                Arg.Any<CancellationToken>())
            .Returns(DocumentsListTests.Kept("till.jpg", DocumentKind.Warranty));

        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        Render<MudSnackbarProvider>();
        IRenderedComponent<DocumentsPage> cut = RenderPage();
        cut.WaitForState(() => cut.Markup.Contains("KETTLE", StringComparison.Ordinal));

        // Act
        await cut.FindAll("button").Single(static x => x.TextContent.Trim() == "Documents (1)").ClickAsync(new());
        dialogs.WaitForState(() => dialogs.Markup.Contains("till.jpg", StringComparison.Ordinal));
        await RowMenu.ChooseAsync(dialogs, popovers, "till.jpg", "Mark as warranty");

        // Assert, once on opening and once after the change
        const string listed = nameof(IDocumentsService.GetDocumentedTransactionsAsync);

        cut.WaitForState(() =>
            _documentsService.ReceivedCalls().Count(static x => x.GetMethodInfo().Name == listed) == 2);

        await Assert.That(dialogs.Markup).Contains("Warranty, 2 KB");
    }

    [Test]
    public async Task ReadOnly_OffersTheDocumentsButNotTheDates()
    {
        // Arrange
        Show(DocumentsListTests.Documented("SOFA", warrantyUntil: new DateOnly(2028, 1, 1),
            documents: [DocumentsListTests.Kept("claim.pdf", DocumentKind.Warranty, canDelete: false)],
            isReadOnly: true));

        // Act
        IRenderedComponent<DocumentsPage> cut = RenderPage();

        // Assert
        cut.WaitForState(() => cut.Markup.Contains("SOFA", StringComparison.Ordinal));
        List<string> buttons = cut.FindAll(".ft-list .mud-button").Select(static x => x.TextContent.Trim()).ToList();
        await Assert.That(buttons).IsEquivalentTo(["Documents (1)"]);
    }

    private static AngleSharp.Dom.IElement KindChip(IRenderedComponent<DocumentsPage> cut, string kind) =>
        cut.FindAll(".mud-chip").Single(x => x.TextContent.Trim() == kind);

    private void Show(params DocumentedTransaction[] documented) =>
        _documentsService.GetDocumentedTransactionsAsync(Arg.Any<CancellationToken>()).Returns([.. documented]);

    private IRenderedComponent<DocumentsPage> RenderPage() =>
        Render<DocumentsPage>(p => p.AddCascadingValue(_applicationState));
}
