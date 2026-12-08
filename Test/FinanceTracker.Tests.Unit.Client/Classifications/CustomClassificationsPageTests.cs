using AngleSharp.Dom;
using Bunit;
using FinanceTracker.Client;
using FinanceTracker.Client.Common;
using FinanceTracker.Client.Pages;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Classifications;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Validation;
using FluentValidation;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace FinanceTracker.Tests.Unit.Client.Classifications;

public class CustomClassificationsPageTests : ComponentTestBase
{
    private readonly IClassificationService _classificationService = Substitute.For<IClassificationService>();
    private readonly Classification _holiday = new() { ClassificationId = Guid.NewGuid(), Tag = "Holiday" };
    private readonly Classification _kids = new() { ClassificationId = Guid.NewGuid(), Tag = "Kids" };

    private readonly Classification _trips = new()
    {
        ClassificationId = Guid.NewGuid(), Tag = "Trips", SharedBy = "Sam Taylor", CanChange = true
    };

    private readonly Classification _gifts = new()
    {
        ClassificationId = Guid.NewGuid(), Tag = "Gifts", SharedBy = "Sam Taylor", CanChange = false,
        Group = TagGroup.Want
    };

    private readonly ApplicationState _applicationState = new();

    public CustomClassificationsPageTests()
    {
        AddBunitPersistentComponentState();
        Services.AddScoped<IValidator<AddClassifications>, AddClassificationsRequestValidator>();
        _classificationService.GetAllCustomClassificationsAsync(Arg.Any<CancellationToken>())
            .Returns(_ => new[] { _holiday, _kids, _trips, _gifts }.ToAsyncEnumerable());
        Services.AddSingleton(_classificationService);
    }

    [Test]
    public async Task SharedTag_SaysWhoSharesIt_AndCanOnlyBeRenamedWhenAllowed()
    {
        // Arrange
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<CustomClassifications> cut =
            Render<CustomClassifications>(p => p.AddCascadingValue(_applicationState));

        // Act
        IReadOnlyList<(string Text, bool Disabled)> tripsItems = await RowMenu.ItemsAsync(cut, popovers, "Trips");

        // Assert, only its owner deletes it, and one they can only see has no menu at all
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Shared by Sam Taylor");
            await Assert.That(tripsItems.Select(static x => x.Text)).IsEquivalentTo(["Rename"]);
            await Assert.That(cut.FindAll("button[aria-label='Actions for Gifts']")).IsEmpty();
        }
    }

    [Test]
    public async Task Group_Chosen_SavesItAndSaysSo()
    {
        // Arrange
        _classificationService.ChangeTagGroupAsync(_holiday.ClassificationId, Arg.Any<ChangeTagGroup>(),
                Arg.Any<CancellationToken>())
            .Returns(new Classification
            {
                ClassificationId = _holiday.ClassificationId, Tag = "Holiday", Group = TagGroup.Want
            });
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<MudSnackbarProvider> snackbars = Render<MudSnackbarProvider>();
        IRenderedComponent<CustomClassifications> cut =
            Render<CustomClassifications>(p => p.AddCascadingValue(_applicationState));

        // Act
        await GroupSelect(cut, "Holiday").MouseDownAsync(new MouseEventArgs());
        IReadOnlyList<string> offered = popovers.WaitForElements(".mud-popover-open .mud-list-item")
            .Select(static x => x.TextContent.Trim()).ToList();
        await popovers.FindAll(".mud-popover-open .mud-list-item").Single(static x => x.TextContent.Trim() == "Want")
            .ClickAsync(new MouseEventArgs());
        snackbars.WaitForState(() => snackbars.Markup.Contains("is a want now"));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(offered).IsEquivalentTo(["Need", "Want", "Savings"],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);
            await _classificationService.Received(1).ChangeTagGroupAsync(_holiday.ClassificationId,
                Arg.Is<ChangeTagGroup>(static x => x.Group == TagGroup.Want), Arg.Any<CancellationToken>());
            await Assert.That(snackbars.Markup).Contains("\"Holiday\" is a want now");
        }
    }

    [Test]
    public async Task Group_WhenItFails_SaysSo()
    {
        // Arrange
        _classificationService.ChangeTagGroupAsync(_holiday.ClassificationId, Arg.Any<ChangeTagGroup>(),
                Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("The server didn't answer"));
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<MudSnackbarProvider> snackbars = Render<MudSnackbarProvider>();
        IRenderedComponent<CustomClassifications> cut =
            Render<CustomClassifications>(p => p.AddCascadingValue(_applicationState));

        // Act
        await GroupSelect(cut, "Holiday").MouseDownAsync(new MouseEventArgs());
        await popovers.WaitForElements(".mud-popover-open .mud-list-item")
            .Single(static x => x.TextContent.Trim() == "Need").ClickAsync(new MouseEventArgs());

        // Assert
        snackbars.WaitForState(() => snackbars.Markup.Contains("Couldn't change that tag's group, try again"));
    }

    [Test]
    public async Task Group_OfATagTheyCantChange_IsShownWithoutAChoice()
    {
        // Act
        IRenderedComponent<CustomClassifications> cut =
            Render<CustomClassifications>(p => p.AddCascadingValue(_applicationState));

        // Assert
        IElement gifts = Row(cut, "Gifts");
        using (Assert.Multiple())
        {
            await Assert.That(gifts.QuerySelector(".mud-select")).IsNull();
            await Assert.That(gifts.TextContent).Contains("Want");
            await Assert.That(Row(cut, "Trips").QuerySelector(".mud-select")).IsNotNull();
        }
    }

    [Test]
    public async Task Rename_SavesTheNewNameAndShowsIt()
    {
        // Arrange
        _classificationService.RenameCustomClassificationAsync(_holiday.ClassificationId,
                Arg.Any<RenameClassification>(), Arg.Any<CancellationToken>())
            .Returns(new Classification { ClassificationId = _holiday.ClassificationId, Tag = "Travel" });
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<CustomClassifications> cut =
            Render<CustomClassifications>(p => p.AddCascadingValue(_applicationState));

        // Act
        Task choosing = await RowMenu.StartAsync(cut, popovers, "Holiday", "Rename");
        IElement field = dialogs.WaitForElement(".mud-dialog input");
        string shown = field.GetAttribute("value") ?? string.Empty;
        field.Input("Travel");
        await RowMenu.ConfirmAsync(dialogs, "OK");
        await choosing;
        cut.WaitForState(() => cut.Markup.Contains("Travel"));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(shown).IsEqualTo("Holiday");
            await _classificationService.Received(1).RenameCustomClassificationAsync(_holiday.ClassificationId,
                Arg.Is<RenameClassification>(x => x.Tag == "Travel"), Arg.Any<CancellationToken>());
            await Assert.That(cut.Markup).Contains("Travel");
        }
    }

    [Test]
    public async Task Rename_ToATagTheyAlreadyHave_SaysSoAndKeepsTheName()
    {
        // Arrange
        _classificationService.RenameCustomClassificationAsync(_holiday.ClassificationId,
                Arg.Any<RenameClassification>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new NameTakenException(NameTakenException.Tag, "Kids"));
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<MudSnackbarProvider> snackbars = Render<MudSnackbarProvider>();
        IRenderedComponent<CustomClassifications> cut =
            Render<CustomClassifications>(p => p.AddCascadingValue(_applicationState));

        // Act
        Task choosing = await RowMenu.StartAsync(cut, popovers, "Holiday", "Rename");
        dialogs.WaitForElement(".mud-dialog input").Input("Kids");
        await RowMenu.ConfirmAsync(dialogs, "OK");
        await choosing;

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(snackbars.Markup).Contains("You already have a tag called Kids");
            await Assert.That(cut.FindAll("[aria-label='Actions for Holiday']")).Count().IsEqualTo(1);
        }
    }

    [Test]
    public async Task Delete_Confirmed_DeletesTheTagAndTakesItOffTheList()
    {
        // Arrange
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<CustomClassifications> cut =
            Render<CustomClassifications>(p => p.AddCascadingValue(_applicationState));

        // Act
        Task choosing = await RowMenu.StartAsync(cut, popovers, "Kids", "Delete");
        await RowMenu.ConfirmAsync(dialogs, "Delete");
        await choosing;

        // Assert
        using (Assert.Multiple())
        {
            await _classificationService.Received(1)
                .RemoveCustomClassificationAsync(_kids.ClassificationId, Arg.Any<CancellationToken>());
            await Assert.That(cut.FindAll("[aria-label='Actions for Kids']")).IsEmpty();
        }
    }

    [Test]
    public async Task Delete_Cancelled_KeepsTheTag()
    {
        // Arrange
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<CustomClassifications> cut =
            Render<CustomClassifications>(p => p.AddCascadingValue(_applicationState));

        // Act
        Task choosing = await RowMenu.StartAsync(cut, popovers, "Kids", "Delete");
        await RowMenu.ConfirmAsync(dialogs, "Cancel");
        await choosing;

        // Assert
        await _classificationService.DidNotReceive()
            .RemoveCustomClassificationAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    private static IElement Row(IRenderedComponent<CustomClassifications> cut, string tag) =>
        cut.FindAll(".ft-list__row")
            .Single(x => x.QuerySelector(".ft-list__main .mud-typography")?.TextContent.Trim() == tag);

    private static IElement GroupSelect(IRenderedComponent<CustomClassifications> cut, string tag) =>
        Row(cut, tag).QuerySelector(".mud-input-control")!;
}
