using AngleSharp.Dom;
using Bunit;
using FinanceTracker.Client.Common;
using FinanceTracker.Client.Components.MoneyOwed;
using FinanceTracker.Contracts.MoneyOwed;
using FinanceTracker.Contracts.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NSubstitute;
using OwedPage = FinanceTracker.Client.Pages.Money.MoneyOwed;

namespace FinanceTracker.Tests.Unit.Client.MoneyOwed;

public class MoneyOwedPageTests : ComponentTestBase
{
    private readonly IMoneyOwedService _moneyOwedService = Substitute.For<IMoneyOwedService>();
    private readonly ApplicationState _applicationState = new();

    public MoneyOwedPageTests()
    {
        Services.AddSingleton(_moneyOwedService);
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
    }

    [Test]
    public async Task Render_Nothing_SaysHowToStart()
    {
        // Arrange
        _moneyOwedService.GetOwedAsync(Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<OwedMoney>());

        // Act
        IRenderedComponent<OwedPage> cut = RenderPage();

        // Assert
        cut.WaitForState(() => cut.Markup.Contains("Nothing to come", StringComparison.Ordinal));
        await Assert.That(cut.Markup).Contains("Expecting money back");
    }

    [Test]
    public async Task GotIt_ChoosingTheMoneyIn_TicksItOffAndMovesItToCameBack()
    {
        // Arrange
        using CultureScope culture = new();
        OwedMoney waiting = MoneyOwedTextTests.Owed(from: "Sam", late: true);
        MoneyInChoice sam = MoneyBackDialogTests.Choice("SAM SMITH", 30m);
        bool tickedOff = false;

        _moneyOwedService.GetOwedAsync(Arg.Any<CancellationToken>())
            .Returns(_ => tickedOff
                ? new[] { Back(waiting) }.ToAsyncEnumerable()
                : new[] { waiting }.ToAsyncEnumerable());

        _moneyOwedService.GetMoneyInAsync(waiting.Id, Arg.Any<CancellationToken>())
            .Returns(_ => new[] { sam }.ToAsyncEnumerable());

        _moneyOwedService.TickOffAsync(waiting.Id, Arg.Any<TickOffMoneyBack>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                tickedOff = true;
                return Task.CompletedTask;
            });

        Render<MudPopoverProvider>();
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        Render<MudSnackbarProvider>();
        IRenderedComponent<OwedPage> cut = RenderPage();
        cut.WaitForState(() => cut.FindAll(".ft-owed").Count == 1);

        // Act
        Task tickingOff = cut.FindAll("button").Single(x => x.TextContent.Trim() == "Got it").ClickAsync(new());
        await RowMenu.ConfirmAsync(dialogs, "OK");
        await tickingOff;

        // Assert
        cut.WaitForState(() => cut.Markup.Contains("Came back", StringComparison.Ordinal));

        using (Assert.Multiple())
        {
            await _moneyOwedService.Received(1).TickOffAsync(waiting.Id,
                Arg.Is<TickOffMoneyBack>(x => x.TransactionId == sam.TransactionId), Arg.Any<CancellationToken>());

            await Assert.That(cut.Markup).Contains("Nothing to come");
        }
    }

    [Test]
    public async Task Change_CameBack_SavesTheMoneyInChosen()
    {
        // Arrange
        using CultureScope culture = new();
        MoneyInChoice wrong = MoneyBackDialogTests.Choice("ALEX JONES", 30m);
        MoneyInChoice sam = MoneyBackDialogTests.Choice("SAM SMITH", 30m);

        OwedMoney back = MoneyOwedTextTests.Owed(backOn: new DateOnly(2026, 12, 3),
            backTransactionId: wrong.TransactionId, backDescription: wrong.Description);

        _moneyOwedService.GetOwedAsync(Arg.Any<CancellationToken>())
            .Returns(_ => new[] { back }.ToAsyncEnumerable());

        _moneyOwedService.GetMoneyInAsync(back.Id, Arg.Any<CancellationToken>())
            .Returns(_ => new[] { wrong, sam }.ToAsyncEnumerable());

        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        Render<MudSnackbarProvider>();
        IRenderedComponent<OwedPage> cut = RenderPage();
        cut.WaitForState(() => cut.Markup.Contains("as ALEX JONES", StringComparison.Ordinal));

        // Act
        Task changing = cut.FindAll("button").Single(x => x.TextContent.Trim() == "Change").ClickAsync(new());

        IElement select = dialogs.WaitForElements(".mud-input-control")
            .Single(x => x.QuerySelector("label")?.TextContent.Trim() == "Came back as");

        await select.MouseDownAsync(new MouseEventArgs());

        await popovers.WaitForElements(".mud-popover-open .mud-list-item")
            .Single(x => x.TextContent.Trim() == MoneyOwedText.Choice(sam))
            .ClickAsync(new MouseEventArgs());

        await RowMenu.ConfirmAsync(dialogs, "OK");
        await changing;

        // Assert
        await _moneyOwedService.Received(1).TickOffAsync(back.Id,
            Arg.Is<TickOffMoneyBack>(x => x.TransactionId == sam.TransactionId), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Remove_Confirmed_TakesItOffTheList()
    {
        // Arrange
        OwedMoney waiting = MoneyOwedTextTests.Owed();

        _moneyOwedService.GetOwedAsync(Arg.Any<CancellationToken>())
            .Returns(_ => new[] { waiting }.ToAsyncEnumerable());

        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        Render<MudSnackbarProvider>();
        IRenderedComponent<OwedPage> cut = RenderPage();
        cut.WaitForState(() => cut.FindAll(".ft-owed").Count == 1);

        // Act
        Task removing = cut.FindAll("button").Single(x => x.TextContent.Trim() == "Remove").ClickAsync(new());
        await RowMenu.ConfirmAsync(dialogs, "Remove");
        await removing;

        // Assert
        cut.WaitForState(() => cut.FindAll(".ft-owed").Count == 0);
        await _moneyOwedService.Received(1).RemoveAsync(waiting.Id, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Remove_Cancelled_KeepsIt()
    {
        // Arrange
        OwedMoney waiting = MoneyOwedTextTests.Owed();

        _moneyOwedService.GetOwedAsync(Arg.Any<CancellationToken>())
            .Returns(_ => new[] { waiting }.ToAsyncEnumerable());

        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<OwedPage> cut = RenderPage();
        cut.WaitForState(() => cut.FindAll(".ft-owed").Count == 1);

        // Act
        Task removing = cut.FindAll("button").Single(x => x.TextContent.Trim() == "Remove").ClickAsync(new());
        await RowMenu.ConfirmAsync(dialogs, "Cancel");
        await removing;

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.FindAll(".ft-owed").Count).IsEqualTo(1);
            await _moneyOwedService.DidNotReceive().RemoveAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        }
    }

    private IRenderedComponent<OwedPage> RenderPage() =>
        Render<OwedPage>(p => p.AddCascadingValue(_applicationState));

    private static OwedMoney Back(OwedMoney owed) => new()
    {
        Id = owed.Id,
        TransactionId = owed.TransactionId,
        Description = owed.Description,
        PaidOn = owed.PaidOn,
        Paid = owed.Paid,
        Amount = owed.Amount,
        From = owed.From,
        DueOn = owed.DueOn,
        BackOn = owed.DueOn,
        TickedOff = true
    };
}
