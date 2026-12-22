using Bunit;
using FinanceTracker.Client.Common;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.SettleUp;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NSubstitute;
using SettleUpPage = FinanceTracker.Client.Pages.Money.SettleUp;

namespace FinanceTracker.Tests.Unit.Client.SettleUp;

public class SettleUpPageTests : ComponentTestBase
{
    private readonly ISettleUpService _settleUpService = Substitute.For<ISettleUpService>();
    private readonly ApplicationState _applicationState = new();

    public SettleUpPageTests()
    {
        Services.AddSingleton(_settleUpService);
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
    }

    [Test]
    public async Task Render_NoOne_SaysHowToStart()
    {
        // Arrange
        _settleUpService.GetPeopleAsync(Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<SettleUpPerson>());

        // Act
        IRenderedComponent<SettleUpPage> cut = RenderPage();

        // Assert
        cut.WaitForState(() => cut.Markup.Contains("No one to settle up with", StringComparison.Ordinal));
        await Assert.That(cut.Markup).Contains("split a payment");
    }

    [Test]
    public async Task Render_SomeoneWhoOwes_ShowsTheBalanceAndWhatsBetweenThem()
    {
        // Arrange
        using CultureScope culture = new();

        SettleUpPerson sam = SettleUpTextTests.Person(20m,
            entries: [SettleUpTextTests.Entry(SettleUpEntryKind.YouShared, 20m)]);

        _settleUpService.GetPeopleAsync(Arg.Any<CancellationToken>()).Returns(_ => new[] { sam }.ToAsyncEnumerable());

        // Act
        IRenderedComponent<SettleUpPage> cut = RenderPage();

        // Assert
        cut.WaitForState(() => cut.Markup.Contains("Sam Smith owes you £20.00", StringComparison.Ordinal));

        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("SUPERMARKET");
            await Assert.That(cut.Markup).Contains("+£20.00");
            await Assert.That(cut.Markup).Contains("1 person to settle up with");
        }
    }

    [Test]
    public async Task CountIt_RecordsThePayment_AndShowsWhatsLeft()
    {
        // Arrange
        using CultureScope culture = new();
        SettlementOffer offer = SettleUpTextTests.Offer(15m, SettlementDirection.TheyPaid);
        SettleUpPerson sam = SettleUpTextTests.Person(20m, offers: [offer]);
        _settleUpService.GetPeopleAsync(Arg.Any<CancellationToken>()).Returns(_ => new[] { sam }.ToAsyncEnumerable());

        _settleUpService.SettleAsync(sam.HouseholdMemberId!.Value, Arg.Any<RecordSettlement>(),
                Arg.Any<CancellationToken>())
            .Returns(SettleUpTextTests.Person(5m));

        Render<MudSnackbarProvider>();
        IRenderedComponent<SettleUpPage> cut = RenderPage();
        cut.WaitForState(() => cut.Markup.Contains("Count it", StringComparison.Ordinal));

        // Act
        await cut.FindAll("button").Single(x => x.TextContent.Trim() == "Count it").ClickAsync(new());

        // Assert
        cut.WaitForState(() => cut.Markup.Contains("Sam Smith owes you £5.00", StringComparison.Ordinal));

        await _settleUpService.Received(1).SettleAsync(sam.HouseholdMemberId.Value,
            Arg.Is<RecordSettlement>(x => x.TransactionId == offer.TransactionId && x.Amount == 15m &&
                                          x.Direction == SettlementDirection.TheyPaid),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task NotThis_StopsOfferingIt()
    {
        // Arrange
        using CultureScope culture = new();
        SettlementOffer offer = SettleUpTextTests.Offer(15m, SettlementDirection.TheyPaid);
        SettleUpPerson sam = SettleUpTextTests.Person(20m, offers: [offer]);
        _settleUpService.GetPeopleAsync(Arg.Any<CancellationToken>()).Returns(_ => new[] { sam }.ToAsyncEnumerable());
        Render<MudSnackbarProvider>();
        IRenderedComponent<SettleUpPage> cut = RenderPage();
        cut.WaitForState(() => cut.Markup.Contains("Not this", StringComparison.Ordinal));

        // Act
        await cut.FindAll("button").Single(x => x.TextContent.Trim() == "Not this").ClickAsync(new());

        // Assert
        cut.WaitForState(() => !cut.Markup.Contains("Not this", StringComparison.Ordinal));
        await _settleUpService.Received(1).DismissPaymentAsync(offer.TransactionId, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Render_OnlyTheirSide_CantBeMarkedSettled()
    {
        // Arrange
        SettleUpPerson sam = new() { Name = "Sam Smith", Balance = -10m, IsLinked = true };
        _settleUpService.GetPeopleAsync(Arg.Any<CancellationToken>()).Returns(_ => new[] { sam }.ToAsyncEnumerable());

        // Act
        IRenderedComponent<SettleUpPage> cut = RenderPage();

        // Assert
        cut.WaitForState(() => cut.Markup.Contains("Add them in Household", StringComparison.Ordinal));

        await Assert.That(cut.FindAll("button").Any(static x => x.TextContent.Trim() == "Mark as settled"))
            .IsFalse();
    }

    [Test]
    public async Task Render_Square_HasNothingToMarkSettled()
    {
        // Arrange
        using CultureScope culture = new();
        SettleUpPerson sam = SettleUpTextTests.Person(0m);
        _settleUpService.GetPeopleAsync(Arg.Any<CancellationToken>()).Returns(_ => new[] { sam }.ToAsyncEnumerable());

        // Act
        IRenderedComponent<SettleUpPage> cut = RenderPage();

        // Assert
        cut.WaitForState(() => cut.Markup.Contains("You're square with Sam Smith", StringComparison.Ordinal));

        await Assert.That(cut.FindAll("button").Any(static x => x.TextContent.Trim() == "Mark as settled"))
            .IsFalse();
    }

    private IRenderedComponent<SettleUpPage> RenderPage() =>
        Render<SettleUpPage>(p => p.AddCascadingValue(_applicationState));
}
