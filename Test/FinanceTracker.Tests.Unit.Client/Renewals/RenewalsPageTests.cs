using AngleSharp.Dom;
using Bunit;
using FinanceTracker.Client.Common;
using FinanceTracker.Contracts.Assets;
using FinanceTracker.Contracts.Bills;
using FinanceTracker.Contracts.Renewals;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Validation;
using FluentValidation;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NSubstitute;
using RenewalsPage = FinanceTracker.Client.Pages.Money.Renewals;

namespace FinanceTracker.Tests.Unit.Client.Renewals;

public class RenewalsPageTests : ComponentTestBase
{
    private static readonly DateTime Now = new(2026, 11, 2, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly Today = new(2026, 11, 2);

    private readonly IRenewalsService _renewalsService = Substitute.For<IRenewalsService>();
    private readonly ApplicationState _applicationState = new();

    public RenewalsPageTests()
    {
        AddBunitPersistentComponentState();
        Services.AddSingleton(_renewalsService);

        IBillsService bills = Substitute.For<IBillsService>();
        bills.GetBillsAsync(Arg.Any<CancellationToken>()).Returns(_ => AsyncEnumerable.Empty<Bill>());
        Services.AddSingleton(bills);

        IAssetsService assets = Substitute.For<IAssetsService>();
        assets.GetAssetsAsync(Arg.Any<CancellationToken>()).Returns(_ => AsyncEnumerable.Empty<Asset>());
        Services.AddSingleton(assets);

        Services.AddSingleton<TimeProvider>(new FixedTimeProvider(Now));
        Services.AddScoped<IValidator<SaveRenewal>, SaveRenewalValidator>();
        Renewals();
    }

    [Test]
    public async Task Render_DueSoonFirst_ThenTheRest()
    {
        // Arrange
        using CultureScope culture = new();

        Renewals(Renewal("Car insurance", Today.AddDays(20), isDueSoon: true),
            Renewal("Passport", new DateOnly(2030, 5, 1), kind: RenewalKind.Passport));

        // Act
        IRenderedComponent<RenewalsPage> cut = RenderPage();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Due soon");
            await Assert.That(cut.Markup).Contains("Coming up");
            await Assert.That(cut.Markup).Contains("Due 22 Nov 2026 · in 20 days");
            await Assert.That(cut.Markup).Contains("Insurance · Example Insurer");

            await Assert.That(cut.FindAll("a[href^='Renewals/']").Select(static x => x.TextContent.Trim()))
                .IsEquivalentTo(["Car insurance", "Passport"], TUnit.Assertions.Enums.CollectionOrdering.Matching);
        }
    }

    [Test]
    public async Task Render_None_SaysWhatToAdd()
    {
        // Act
        IRenderedComponent<RenewalsPage> cut = RenderPage();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Add your car insurance, MOT or passport");
            await Assert.That(cut.Markup).DoesNotContain("Due soon");
        }
    }

    [Test]
    public async Task Render_JustMeLeavesSomeoneElses_OutOfTheList()
    {
        // Arrange
        Renewals(Renewal("Car insurance", Today.AddDays(90)),
            Renewal("Their passport", Today.AddDays(400), isInView: false));

        // Act
        IRenderedComponent<RenewalsPage> cut = RenderPage();

        // Assert
        await Assert.That(cut.Markup).DoesNotContain("Their passport");
    }

    [Test]
    public async Task AddARenewal_WithNoDate_AsksForOne()
    {
        // Arrange
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        Render<MudPopoverProvider>();
        IRenderedComponent<RenewalsPage> cut = RenderPage();

        Task adding = cut.FindAll("button").Single(static x => x.TextContent.Trim() == "Add a renewal")
            .ClickAsync(new());

        Field(dialogs, "Name").Input("Car insurance");

        // Act
        await dialogs.FindAll("button").Single(static x => x.TextContent.Trim() == "OK").ClickAsync(new());

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(adding.IsCompleted).IsFalse();
            await Assert.That(dialogs.Markup).Contains("Choose when it");

            await _renewalsService.DidNotReceive().AddRenewalAsync(Arg.Any<SaveRenewal>(),
                Arg.Any<CancellationToken>());
        }
    }

    [Test]
    public async Task Edit_SavesWhatWasChanged()
    {
        // Arrange
        Renewal car = Renewal("Car insurance", Today.AddDays(90));
        Renewals(car);

        _renewalsService.UpdateRenewalAsync(car.Id, Arg.Any<SaveRenewal>(), Arg.Any<CancellationToken>())
            .Returns(car);

        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<RenewalsPage> cut = RenderPage();
        Task editing = await RowMenu.StartAsync(cut, popovers, "Car insurance", "Edit");
        Field(dialogs, "Reference").Change("POL-0000");

        // Act
        await dialogs.FindAll("button").Single(static x => x.TextContent.Trim() == "OK").ClickAsync(new());
        await editing.WaitAsync(TestTimeouts.Wait);

        // Assert
        await _renewalsService.Received(1).UpdateRenewalAsync(car.Id,
            Arg.Is<SaveRenewal>(x => x.Name == "Car insurance" && x.Reference == "POL-0000" &&
                                     x.RenewsOn == car.RenewsOn && x.RenewEveryMonths == 12),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Renewed_SavesItAsRenewedToday()
    {
        // Arrange
        Renewal car = Renewal("Car insurance", Today.AddDays(10), isDueSoon: true);
        Renewals(car);
        _renewalsService.RenewAsync(car.Id, Arg.Any<RenewRenewal>(), Arg.Any<CancellationToken>()).Returns(car);

        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<RenewalsPage> cut = RenderPage();
        Task renewing = await RowMenu.StartAsync(cut, popovers, "Car insurance", "Renewed");

        // Act
        await dialogs.WaitForElements(".mud-dialog button").Single(static x => x.TextContent.Trim() == "OK")
            .ClickAsync(new());

        await renewing.WaitAsync(TestTimeouts.Wait);

        // Assert
        await _renewalsService.Received(1).RenewAsync(car.Id, Arg.Is<RenewRenewal>(x => x.RenewedOn == Today),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Delete_Confirmed_DeletesIt()
    {
        // Arrange
        Renewal car = Renewal("Car insurance", Today.AddDays(90));
        Renewals(car);
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<RenewalsPage> cut = RenderPage();
        Task deleting = await RowMenu.StartAsync(cut, popovers, "Car insurance", "Delete");

        // Act
        await RowMenu.ConfirmAsync(dialogs, "Delete");
        await deleting.WaitAsync(TestTimeouts.Wait);

        // Assert
        await _renewalsService.Received(1).DeleteRenewalAsync(car.Id, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Render_SharedWithThem_SaysWhoseAndOnlyItsOwnerDeletesIt()
    {
        // Arrange
        Renewals(Renewal("Home insurance", Today.AddDays(90), sharedBy: "Jane Doe"),
            Renewal("Their passport", Today.AddDays(400), sharedBy: "Jane Doe", canChange: false));

        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<RenewalsPage> cut = RenderPage();

        // Act
        IReadOnlyList<(string Text, bool Disabled)> items =
            await RowMenu.ItemsAsync(cut, popovers, "Home insurance");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Jane Doe's · you can change it");
            await Assert.That(cut.Markup).Contains("Jane Doe's · you can see it");
            await Assert.That(cut.FindAll("[aria-label='Actions for Their passport']")).IsEmpty();
            await Assert.That(items.Select(static x => x.Text)).IsEquivalentTo(["Renewed", "Edit"]);
        }
    }

    internal static Renewal Renewal(string name, DateOnly renewsOn, RenewalKind kind = RenewalKind.Insurance,
        bool isDueSoon = false, string? sharedBy = null, bool canChange = true, bool isInView = true) => new()
    {
        Id = Guid.NewGuid(),
        Name = name,
        Kind = kind,
        Provider = kind == RenewalKind.Insurance ? "Example Insurer" : null,
        RenewsOn = renewsOn,
        RenewEveryMonths = 12,
        RemindDaysBefore = 30,
        IsDueSoon = isDueSoon,
        SharedBy = sharedBy,
        CanChange = canChange,
        IsInView = isInView
    };

    private void Renewals(params Renewal[] renewals) =>
        _renewalsService.GetRenewalsAsync(Arg.Any<CancellationToken>()).Returns(_ => renewals.ToList());

    private static IElement Field(IRenderedComponent<MudDialogProvider> dialogs, string label) =>
        dialogs.WaitForElements(".mud-dialog .mud-input-control")
            .Single(x => x.QuerySelector("label")?.TextContent.Trim() == label)
            .QuerySelector("input")!;

    private IRenderedComponent<RenewalsPage> RenderPage()
    {
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));

        return Render<RenewalsPage>(p => p.AddCascadingValue(_applicationState));
    }
}
