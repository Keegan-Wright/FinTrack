#if DEBUG
using AngleSharp.Dom;
using Bunit;
using FinanceTracker.Client;
using FinanceTracker.Client.Common;
using FinanceTracker.Client.Layout;
using FinanceTracker.Client.Pages;
using FinanceTracker.Contracts.Imports;
using FinanceTracker.Contracts.Renewals;
using FinanceTracker.Contracts.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Client.Debug;

/// <summary>
/// The Debug page's test history, and its link in the menu. Debug builds only.
/// </summary>
public class DebugPageTests : ComponentTestBase
{
    private readonly IImportsService _importsService = Substitute.For<IImportsService>();
    private readonly IRenewalsService _renewalsService = Substitute.For<IRenewalsService>();
    private readonly ApplicationState _applicationState = new();

    public DebugPageTests()
    {
        AddBunitPersistentComponentState();
        AddAuthorization().SetAuthorized("someone");
        Services.AddSingleton(_importsService);
        _importsService.GetImportsAsync(Arg.Any<CancellationToken>()).Returns([]);
        Services.AddSingleton(_renewalsService);
        _renewalsService.GetRenewalsAsync(Arg.Any<CancellationToken>()).Returns([]);

        Services.AddSingleton<TimeProvider>(new FixedTimeProvider(new DateTime(2026, 11, 2, 12, 0, 0,
            DateTimeKind.Utc)));

        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
    }

    [Test]
    public async Task Render_NoCopies_SaysSoAndCantRemove()
    {
        // Act
        IRenderedComponent<DebugPage> cut = RenderPage();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("No copies yet.");
            await Assert.That(Button(cut, "Remove the copies").HasAttribute("disabled")).IsTrue();
        }
    }

    [Test]
    public async Task Copy_CopiesThenCountsTheCopiesLeavingOtherImportsOut()
    {
        // Arrange
        bool copied = false;
        _importsService.When(x => x.CopyHistoryBackAsync(Arg.Any<CancellationToken>())).Do(_ => copied = true);

        _importsService.GetImportsAsync(Arg.Any<CancellationToken>())
            .Returns(_ => copied ? [Copy(120), Copy(30), Import("statement.csv", 12)] : []);

        Render<MudSnackbarProvider>();
        IRenderedComponent<DebugPage> cut = RenderPage();

        // Act
        await Button(cut, "Copy history back").ClickAsync(new());

        // Assert
        cut.WaitForState(() => cut.Markup.Contains("150 copied transactions in 2 accounts.", StringComparison.Ordinal));
        await _importsService.Received(1).CopyHistoryBackAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Remove_Confirmed_UndoesEachCopyOnly()
    {
        // Arrange
        PastImport first = Copy(120);
        PastImport second = Copy(30);
        PastImport statement = Import("statement.csv", 12);
        _importsService.GetImportsAsync(Arg.Any<CancellationToken>()).Returns([first, second, statement]);
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        Render<MudSnackbarProvider>();
        IRenderedComponent<DebugPage> cut = RenderPage();

        // Act
        Task removing = Button(cut, "Remove the copies").ClickAsync(new());
        dialogs.WaitForState(() => dialogs.Markup.Contains("Remove the test history?", StringComparison.Ordinal));
        await RowMenu.ConfirmAsync(dialogs, "Remove");
        await removing.WaitAsync(TestTimeouts.Wait);

        // Assert
        await _importsService.Received(1).UndoImportAsync(first.Id, Arg.Any<CancellationToken>());
        await _importsService.Received(1).UndoImportAsync(second.Id, Arg.Any<CancellationToken>());
        await _importsService.DidNotReceive().UndoImportAsync(statement.Id, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task NavMenu_HasTheDebugLink()
    {
        // Act
        IRenderedComponent<NavMenu> menu = Render<NavMenu>();

        // Assert
        await Assert.That(menu.FindAll("a.mud-nav-link").Select(static x => x.GetAttribute("href")))
            .Contains("Debug");
    }

    [Test]
    public async Task AddTestRenewals_AddsEachMarkedSoTheyCanBeRemoved()
    {
        // Arrange
        Render<MudSnackbarProvider>();
        IRenderedComponent<DebugPage> cut = RenderPage();

        // Act
        await Button(cut, "Add test renewals").ClickAsync(new());

        // Assert
        using (Assert.Multiple())
        {
            await _renewalsService.Received(6).AddRenewalAsync(Arg.Is<SaveRenewal>(x => x.Notes == "Test renewal"),
                Arg.Any<CancellationToken>());

            await _renewalsService.Received(1).AddRenewalAsync(
                Arg.Is<SaveRenewal>(x => x.Kind == RenewalKind.Mot && x.RenewsOn == new DateOnly(2026, 10, 30)),
                Arg.Any<CancellationToken>());
        }
    }

    [Test]
    public async Task RemoveTestRenewals_DeletesOnlyTheTestOnes()
    {
        // Arrange
        Renewal test = new() { Id = Guid.NewGuid(), Name = "MOT", Notes = "Test renewal" };
        Renewal own = new() { Id = Guid.NewGuid(), Name = "Car insurance", Notes = "Both drivers" };
        _renewalsService.GetRenewalsAsync(Arg.Any<CancellationToken>()).Returns([test, own]);
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        Render<MudSnackbarProvider>();
        IRenderedComponent<DebugPage> cut = RenderPage();
        Task removing = Button(cut, "Remove test renewals").ClickAsync(new());

        // Act
        await RowMenu.ConfirmAsync(dialogs, "Remove");
        await removing.WaitAsync(TestTimeouts.Wait);

        // Assert
        using (Assert.Multiple())
        {
            await _renewalsService.Received(1).DeleteRenewalAsync(test.Id, Arg.Any<CancellationToken>());
            await _renewalsService.DidNotReceive().DeleteRenewalAsync(own.Id, Arg.Any<CancellationToken>());
        }
    }

    private static PastImport Copy(int transactions) => Import(TestHistory.FileName, transactions);

    private static PastImport Import(string fileName, int transactions) => new()
    {
        Id = Guid.NewGuid(),
        AccountId = Guid.NewGuid(),
        AccountName = "Current",
        FileName = fileName,
        ImportedAt = new DateTime(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc),
        From = new DateOnly(2025, 1, 1),
        To = new DateOnly(2026, 5, 31),
        TransactionCount = transactions
    };

    private IRenderedComponent<DebugPage> RenderPage() =>
        Render<DebugPage>(p => p.AddCascadingValue(_applicationState));

    private static IElement Button(IRenderedComponent<DebugPage> cut, string text) =>
        cut.FindAll("button").Single(x => x.TextContent.Trim() == text);
}
#endif
