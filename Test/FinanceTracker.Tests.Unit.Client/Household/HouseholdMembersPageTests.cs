using AngleSharp.Dom;
using Bunit;
using FinanceTracker.Client.Common;
using FinanceTracker.Client.Pages.Settings;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.HouseholdMember;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Sharing;
using FinanceTracker.Contracts.Validation;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace FinanceTracker.Tests.Unit.Client.Household;

public class HouseholdMembersPageTests : ComponentTestBase
{
    private readonly IHouseholdMemberService _householdMemberService = Substitute.For<IHouseholdMemberService>();

    private readonly HouseholdMember _partner = new()
    {
        Id = Guid.NewGuid(),
        FirstName = "Jane",
        LastName = "Smith",
        MonthlyIncome = 2_000m
    };

    private readonly HouseholdMember _you = new()
    {
        Id = Guid.NewGuid(),
        IsYou = true,
        IncomeFollowsPay = true,
        FirstName = "Alex",
        LastName = "Example",
        MonthlyIncome = 2_400m
    };

    private readonly ApplicationState _applicationState = new();

    public HouseholdMembersPageTests()
    {
        AddBunitPersistentComponentState();
        Services.AddScoped<IValidator<AddHouseholdMember>, AddHouseholdMemberRequestValidator>();
        Services.AddScoped<IValidator<UpdateOwnIncome>, UpdateOwnIncomeValidator>();

        _householdMemberService.GetHouseholdMembersAsync(Arg.Any<CancellationToken>())
            .Returns(_ => new[] { _partner }.ToAsyncEnumerable());

        Services.AddSingleton(_householdMemberService);
    }

    [Test]
    public async Task Menu_OffersEditRecogniseAndDelete()
    {
        // Arrange
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();

        IRenderedComponent<HouseholdMembers>
            cut = Render<HouseholdMembers>(p => p.AddCascadingValue(_applicationState));

        // Act
        IReadOnlyList<(string Text, bool Disabled)> items = await RowMenu.ItemsAsync(cut, popovers, "Jane Smith");

        // Assert
        await Assert.That(items.Select(static x => x.Text)).IsEquivalentTo(
            ["Edit", "Recognise their payments", "Delete"], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task Render_TheUser_ComesFirst_WhereTheirIncomeComesFrom()
    {
        // Arrange
        using CultureScope culture = new();
        WithTheUser();

        // Act
        IRenderedComponent<HouseholdMembers>
            cut = Render<HouseholdMembers>(p => p.AddCascadingValue(_applicationState));

        // Assert
        cut.WaitForState(() => cut.Markup.Contains("Alex Example", StringComparison.Ordinal));

        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup.IndexOf("Alex Example", StringComparison.Ordinal))
                .IsLessThan(cut.Markup.IndexOf("Jane Smith", StringComparison.Ordinal));

            await Assert.That(cut.Markup).Contains("You · income from your pay");
            await Assert.That(cut.Markup).Contains("2 people · £4,400.00 a month combined");
        }
    }

    [Test]
    public async Task Menu_ForTheUser_OnlyChangesTheirIncome()
    {
        // Arrange
        WithTheUser();
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();

        IRenderedComponent<HouseholdMembers>
            cut = Render<HouseholdMembers>(p => p.AddCascadingValue(_applicationState));

        // Act
        IReadOnlyList<(string Text, bool Disabled)> items = await RowMenu.ItemsAsync(cut, popovers, "Alex Example");

        // Assert
        await Assert.That(items.Select(static x => x.Text)).IsEquivalentTo(["Change your income"]);
    }

    [Test]
    public async Task ChangeYourIncome_ToAnAmount_SavesItInPlaceOfPay()
    {
        // Arrange
        using CultureScope culture = new();
        WithTheUser();

        _householdMemberService.UpdateOwnIncomeAsync(Arg.Any<UpdateOwnIncome>(), Arg.Any<CancellationToken>())
            .Returns(new HouseholdMember
            {
                Id = _you.Id, IsYou = true, FirstName = "Alex", LastName = "Example", MonthlyIncome = 3_000m
            });

        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();

        IRenderedComponent<HouseholdMembers>
            cut = Render<HouseholdMembers>(p => p.AddCascadingValue(_applicationState));

        // Act
        Task choosing = await RowMenu.StartAsync(cut, popovers, "Alex Example", "Change your income");
        dialogs.Find("input[type=checkbox]").Change(false);
        Field(dialogs, "Monthly income").Input("3000");
        await RowMenu.ConfirmAsync(dialogs, "OK");
        await choosing;
        cut.WaitForState(() => cut.Markup.Contains("You · income as you gave it", StringComparison.Ordinal));

        // Assert
        await _householdMemberService.Received(1).UpdateOwnIncomeAsync(
            Arg.Is<UpdateOwnIncome>(x => !x.FollowsPay && x.MonthlyIncome == 3_000m), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task LinkingToSomeoneTheyShareWith_SavesIt_AndOffersToUnlink()
    {
        // Arrange
        UserLink sam = new()
        {
            Id = Guid.NewGuid(), Name = "Sam Taylor", Username = "sam", State = LinkState.Linked,
            Since = new DateTime(2026, 11, 3, 12, 0, 0, DateTimeKind.Local)
        };

        ISharingService sharing = Substitute.For<ISharingService>();
        sharing.GetPeopleAsync(Arg.Any<CancellationToken>()).Returns(_ => new[] { sam }.ToAsyncEnumerable());
        Services.AddSingleton(sharing);

        _householdMemberService.LinkHouseholdMemberAsync(_partner.Id, Arg.Any<LinkHouseholdMember>(),
                Arg.Any<CancellationToken>())
            .Returns(new HouseholdMember
            {
                Id = _partner.Id, FirstName = "Sam", LastName = "Taylor", MonthlyIncome = 2_000m,
                LinkedUserId = Guid.NewGuid(), LinkedUsername = "sam"
            });

        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();

        IRenderedComponent<HouseholdMembers>
            cut = Render<HouseholdMembers>(p => p.AddCascadingValue(_applicationState));

        // Act
        await RowMenu.ChooseAsync(cut, popovers, "Jane Smith", "This is Sam Taylor");
        cut.WaitForState(() => cut.Markup.Contains("This is @sam"));
        IReadOnlyList<(string Text, bool Disabled)> after = await RowMenu.ItemsAsync(cut, popovers, "Sam Taylor");

        // Assert
        using (Assert.Multiple())
        {
            await _householdMemberService.Received(1).LinkHouseholdMemberAsync(_partner.Id,
                Arg.Is<LinkHouseholdMember>(x => x.LinkId == sam.Id), Arg.Any<CancellationToken>());

            await Assert.That(after.Select(static x => x.Text)).Contains("Not @sam any more");
        }
    }

    [Test]
    public async Task Edit_SavesTheNewIncomeAndShowsIt()
    {
        // Arrange
        using CultureScope culture = new();

        _householdMemberService.UpdateHouseholdMemberAsync(_partner.Id, Arg.Any<UpdateHouseholdMember>(),
                Arg.Any<CancellationToken>())
            .Returns(new HouseholdMember
                { Id = _partner.Id, FirstName = "Jane", LastName = "Smith", MonthlyIncome = 2500m });

        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();

        IRenderedComponent<HouseholdMembers>
            cut = Render<HouseholdMembers>(p => p.AddCascadingValue(_applicationState));

        // Act
        Task choosing = await RowMenu.StartAsync(cut, popovers, "Jane Smith", "Edit");
        Field(dialogs, "Monthly income").Input("2500");
        await RowMenu.ConfirmAsync(dialogs, "OK");
        await choosing;
        cut.WaitForState(() => cut.Markup.Contains("£2,500.00"));

        // Assert
        using (Assert.Multiple())
        {
            await _householdMemberService.Received(1).UpdateHouseholdMemberAsync(_partner.Id,
                Arg.Is<UpdateHouseholdMember>(x => x.FirstName == "Jane" && x.LastName == "Smith" &&
                                                   x.MonthlyIncome == 2500m),
                Arg.Any<CancellationToken>());

            await Assert.That(cut.Markup).Contains("£2,500.00");
        }
    }

    [Test]
    public async Task Render_TheirMonthlyIncome_ShowsItAndTheHouseholdsTogether()
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        IRenderedComponent<HouseholdMembers>
            cut = Render<HouseholdMembers>(p => p.AddCascadingValue(_applicationState));

        // Assert
        cut.WaitForState(() => cut.Markup.Contains("Jane Smith", StringComparison.Ordinal));

        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("£2,000.00");
            await Assert.That(cut.Markup).Contains("1 person · £2,000.00 a month combined");
        }
    }

    [Test]
    public async Task Edit_ToSomeoneElsesName_SaysSo()
    {
        // Arrange
        _householdMemberService.UpdateHouseholdMemberAsync(_partner.Id, Arg.Any<UpdateHouseholdMember>(),
                Arg.Any<CancellationToken>())
            .ThrowsAsync(new NameTakenException(NameTakenException.Person, "Sam Smith"));

        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<MudSnackbarProvider> snackbars = Render<MudSnackbarProvider>();

        IRenderedComponent<HouseholdMembers> cut =
            Render<HouseholdMembers>(p => p.AddCascadingValue(_applicationState));

        // Act
        Task choosing = await RowMenu.StartAsync(cut, popovers, "Jane Smith", "Edit");
        Field(dialogs, "First name").Input("Sam");
        await RowMenu.ConfirmAsync(dialogs, "OK");
        await choosing;

        // Assert
        await Assert.That(snackbars.Markup).Contains("You already have a person called Sam Smith");
    }

    [Test]
    public async Task Delete_Confirmed_DeletesThemAndTakesThemOffTheList()
    {
        // Arrange
        _householdMemberService.DeleteHouseholdMemberAsync(_partner.Id, Arg.Any<CancellationToken>()).Returns(true);
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();

        IRenderedComponent<HouseholdMembers>
            cut = Render<HouseholdMembers>(p => p.AddCascadingValue(_applicationState));

        // Act
        Task choosing = await RowMenu.StartAsync(cut, popovers, "Jane Smith", "Delete");
        await RowMenu.ConfirmAsync(dialogs, "Delete");
        await choosing;

        // Assert
        using (Assert.Multiple())
        {
            await _householdMemberService.Received(1)
                .DeleteHouseholdMemberAsync(_partner.Id, Arg.Any<CancellationToken>());

            await Assert.That(cut.FindAll("[aria-label='Actions for Jane Smith']")).IsEmpty();
        }
    }

    private static IElement Field(IRenderedComponent<MudDialogProvider> dialogs, string label) =>
        dialogs.WaitForElements(".mud-dialog .mud-input-control")
            .Single(x => x.QuerySelector("label")?.TextContent.Trim() == label)
            .QuerySelector("input")!;

    /// <summary>
    /// The household has the user in it, as well as the partner.
    /// </summary>
    private void WithTheUser() =>
        _householdMemberService.GetHouseholdMembersAsync(Arg.Any<CancellationToken>())
            .Returns(_ => new[] { _partner, _you }.ToAsyncEnumerable());
}
