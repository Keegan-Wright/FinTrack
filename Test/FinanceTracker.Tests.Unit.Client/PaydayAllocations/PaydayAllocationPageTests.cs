using AngleSharp.Dom;
using Bunit;
using FinanceTracker.Client.Common;
using FinanceTracker.Client.Pages.Planning;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Validation;
using FluentValidation;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace FinanceTracker.Tests.Unit.Client.PaydayAllocations;

public class PaydayAllocationPageTests : ComponentTestBase
{
    private readonly IPaydayAllocationService _paydayAllocationService = Substitute.For<IPaydayAllocationService>();
    private readonly ApplicationState _applicationState = new();

    public PaydayAllocationPageTests()
    {
        AddBunitPersistentComponentState();
        Services.AddScoped<IValidator<SavePaydayAllocation>, SavePaydayAllocationValidator>();
        Services.AddScoped<IValidator<PaydayAllocationLine>, PaydayAllocationLineValidator>();
        Services.AddScoped<IValidator<ChangePaydayLineAmount>, ChangePaydayLineAmountValidator>();
        Services.AddSingleton(_paydayAllocationService);

        _paydayAllocationService.GetAllocationAsync(Arg.Any<CancellationToken>())
            .Returns(YourPaydayAllocationsTests.SetUp());

        _paydayAllocationService.GetChoicesAsync(Arg.Any<CancellationToken>())
            .Returns(YourPaydayAllocationsTests.Choices());

        _paydayAllocationService.SaveAllocationAsync(Arg.Any<SavePaydayAllocation>(), Arg.Any<CancellationToken>())
            .Returns(YourPaydayAllocationsTests.SetUp());

        _paydayAllocationService.TickLineAsync(Arg.Any<Guid>(), Arg.Any<TickPaydayLine>(),
                Arg.Any<CancellationToken>())
            .Returns(YourPaydayAllocationsTests.SetUp());

        _paydayAllocationService.ChangeLineAmountAsync(Arg.Any<Guid>(), Arg.Any<ChangePaydayLineAmount>(),
                Arg.Any<CancellationToken>())
            .Returns(YourPaydayAllocationsTests.SetUp());
    }

    [Test]
    public async Task Render_SetUp_TicksOnlyLinesWithMoneyToMove()
    {
        // Act
        IRenderedComponent<PaydayAllocationPage> cut = RenderPage();

        // Assert, bills and food stay put, what's left goes to the saver
        using (Assert.Multiple())
        {
            await Assert.That(cut.FindAll(".ft-allocation-line__tick input[type=checkbox]").Count).IsEqualTo(1);
            await Assert.That(cut.Markup).Contains("1 line to move");
        }
    }

    [Test]
    public async Task Tick_SendsTheLineDone()
    {
        // Arrange
        IRenderedComponent<PaydayAllocationPage> cut = RenderPage();

        // Act
        await cut.InvokeAsync(() => cut.Find(".ft-allocation-line__tick input[type=checkbox]").Change(true));

        // Assert
        await _paydayAllocationService.Received(1).TickLineAsync(YourPaydayAllocationsTests.RestLineId,
            Arg.Is<TickPaydayLine>(static x => x.IsDone), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Render_SeenMoving_SaysWhenAndThatItsAllMoved()
    {
        // Arrange
        using CultureScope culture = new();
        YourPaydayAllocation allocation = YourPaydayAllocationsTests.SetUp();
        AllocatedPaydayLine rest = allocation.Payday!.Lines[2];

        allocation.Payday.Lines[2] = new AllocatedPaydayLine
        {
            LineId = rest.LineId, Kind = rest.Kind, Destination = rest.Destination,
            DestinationAccountName = rest.DestinationAccountName, Asked = rest.Asked, Given = rest.Given,
            Progress = AllocationLineProgress.Seen, DoneOn = new DateOnly(2026, 11, 2)
        };

        _paydayAllocationService.GetAllocationAsync(Arg.Any<CancellationToken>()).Returns(allocation);

        // Act
        IRenderedComponent<PaydayAllocationPage> cut = RenderPage();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Seen moving on 2 Nov");
            await Assert.That(cut.Markup).Contains("All moved");

            await Assert.That(cut.Find(".ft-allocation-line__tick input[type=checkbox]").HasAttribute("checked"))
                .IsTrue();
        }
    }

    [Test]
    public async Task Render_Household_SaysWhoPaysInAndWhereItGoes()
    {
        // Arrange
        using CultureScope culture = new();

        _paydayAllocationService.GetAllocationAsync(Arg.Any<CancellationToken>())
            .Returns(YourPaydayAllocationsTests.Household());

        // Act
        IRenderedComponent<PaydayAllocationPage> cut = RenderPage();

        // Assert, ticked by transfer rather than by line
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Paid £3,000.00, keeps £550.00");
            await Assert.That(cut.Markup).Contains("£50.00 more than they keep");
            await Assert.That(cut.Markup).Contains("3 transfers to make");
            await Assert.That(cut.Markup).Contains("On to Example Bank");
            await Assert.That(cut.Markup).Contains("£500.00 moved so far");
            await Assert.That(cut.Markup).Contains("Stays in Joint");
            await Assert.That(cut.Find(".ft-allocation-line").TextContent).Contains("To the accounts they're paid from");
            await Assert.That(cut.FindAll(".ft-allocation-line__tick")).IsEmpty();
        }
    }

    [Test]
    public async Task Render_MovingTheRestOn_SaysWhichAccountEachGroupLeaves()
    {
        // Arrange
        using CultureScope culture = new();

        _paydayAllocationService.GetAllocationAsync(Arg.Any<CancellationToken>())
            .Returns(YourPaydayAllocationsTests.HouseholdMovingOn());

        // Act
        IRenderedComponent<PaydayAllocationPage> cut = RenderPage();

        // Assert
        List<string> staying = cut.FindAll(".ft-payday-transfers__stays")
            .Select(static x => x.TextContent.Trim()).ToList();

        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("From Joint to Spending");
            await Assert.That(cut.Markup).Contains("From Spending to Example Bank");
            await Assert.That(staying.Count).IsEqualTo(2);
            await Assert.That(staying[0]).Contains("£1,000.00");
            await Assert.That(staying[1]).Contains("£3,050.00");
            await Assert.That(cut.FindAll(".ft-allocation-line")[1].TextContent).Contains("Stays in Spending");
        }
    }

    [Test]
    public async Task OwnBills_Opened_ListsEachWithTheAccountNamed()
    {
        // Arrange
        using CultureScope culture = new();

        _paydayAllocationService.GetAllocationAsync(Arg.Any<CancellationToken>())
            .Returns(YourPaydayAllocationsTests.Household());

        IRenderedComponent<PaydayAllocationPage> cut = RenderPage();
        bool listedBefore = cut.Markup.Contains("Phone", StringComparison.Ordinal);

        // Act
        await cut.InvokeAsync(() =>
            cut.FindAll("button").Single(static x => x.TextContent.Trim() == "2 bills").Click());

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(listedBefore).IsFalse();
            await Assert.That(cut.Markup).Contains("£600.00 of bills due from Current");
            await Assert.That(cut.Find(".ft-payday-person__bills").TextContent).Contains("Phone, due 3 Nov");
            await Assert.That(cut.FindAll(".ft-payday-person__bills li")).Count().IsEqualTo(2);
        }
    }

    [Test]
    public async Task TickTransfer_SendsItDone()
    {
        // Arrange
        _paydayAllocationService.GetAllocationAsync(Arg.Any<CancellationToken>())
            .Returns(YourPaydayAllocationsTests.Household());

        _paydayAllocationService.TickTransferAsync(Arg.Any<Guid>(), Arg.Any<TickPaydayLine>(),
            Arg.Any<CancellationToken>()).Returns(YourPaydayAllocationsTests.Household());

        IRenderedComponent<PaydayAllocationPage> cut = RenderPage();

        // Act
        await cut.InvokeAsync(() => cut.Find("input[aria-label='Holiday saver, money moved']").Change(true));

        // Assert
        await _paydayAllocationService.Received(1).TickTransferAsync(YourPaydayAllocationsTests.SaverId,
            Arg.Is<TickPaydayLine>(static x => x.IsDone), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task MoveLine_Household_KeepsWhoPaysInAndHowItsShared()
    {
        // Arrange
        _paydayAllocationService.GetAllocationAsync(Arg.Any<CancellationToken>())
            .Returns(YourPaydayAllocationsTests.Household());

        IRenderedComponent<PaydayAllocationPage> cut = RenderPage();

        // Act
        await cut.InvokeAsync(() => cut.Find("button[aria-label='Move Food up']").Click());

        // Assert
        await _paydayAllocationService.Received(1).SaveAllocationAsync(
            Arg.Is<SavePaydayAllocation>(static x => x.Basis == AllocationBasis.HouseholdPay &&
                                                     x.Sharing == PotSharing.KeepSome && x.Payers.Count == 2 &&
                                                     x.IsShownToPayers), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Render_SharedWithYou_ShowsItWithNothingToTick()
    {
        // Arrange
        _paydayAllocationService.GetSharedWithYouAsync(Arg.Any<CancellationToken>()).Returns(
        [
            new SharedPaydayAllocation
            {
                SharedBy = "Alex", AccountName = "Joint", Payday = YourPaydayAllocationsTests.Household().Payday!
            }
        ]);

        // Act
        IRenderedComponent<PaydayAllocationPage> cut = RenderPage();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("household payday");
            await Assert.That(cut.Markup).Contains("Only Alex can change it");
            await Assert.That(cut.FindAll(".ft-payday-transfers__tick")).IsEmpty();
        }
    }

    [Test]
    public async Task ChangeThisPaydaysAmount_SendsItForThatLine()
    {
        // Arrange
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<PaydayAllocationPage> cut = RenderPage();

        // Act
        Task changing = await RowMenu.StartAsync(cut, popovers, "Food", "Change this payday's amount");
        Field(dialogs, "Amount").Input("250");

        await dialogs.FindAll("button").Single(static x => x.TextContent.Trim() == "OK")
            .ClickAsync(new MouseEventArgs());

        await changing;

        // Assert
        await _paydayAllocationService.Received(1).ChangeLineAmountAsync(YourPaydayAllocationsTests.FoodLineId,
            Arg.Is<ChangePaydayLineAmount>(static x => x.Amount == 250m), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task UseTheLinesOwnAmount_OnlyOfferedOnceChanged_ClearsIt()
    {
        // Arrange
        YourPaydayAllocation allocation = YourPaydayAllocationsTests.SetUp();
        AllocatedPaydayLine food = allocation.Payday!.Lines[1];

        allocation.Payday.Lines[1] = new AllocatedPaydayLine
        {
            LineId = food.LineId, Kind = food.Kind, Name = food.Name, Destination = food.Destination,
            Asked = 250m, Given = 250m, AmountThisMonth = 250m, Progress = food.Progress
        };

        _paydayAllocationService.GetAllocationAsync(Arg.Any<CancellationToken>()).Returns(allocation);
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<PaydayAllocationPage> cut = RenderPage();

        List<string> amounts = cut.FindAll(".ft-allocation-line__amount")
            .Select(static x => x.TextContent).ToList();

        IReadOnlyList<(string Text, bool Disabled)> billsItems =
            await RowMenu.ItemsAsync(cut, popovers, "Bills due before next payday");

        // Act
        await RowMenu.ChooseAsync(cut, popovers, "Food", "Use the line's own amount");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(billsItems.Select(static x => x.Text)).DoesNotContain("Use the line's own amount");
            await Assert.That(amounts[0]).DoesNotContain("this payday");
            await Assert.That(amounts[1]).Contains("this payday");

            await _paydayAllocationService.Received(1).ChangeLineAmountAsync(YourPaydayAllocationsTests.FoodLineId,
                Arg.Is<ChangePaydayLineAmount>(static x => x.Amount == null), Arg.Any<CancellationToken>());
        }
    }

    [Test]
    public async Task Render_SetUp_ShowsEachLineInOrderWithWhatItGets()
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        IRenderedComponent<PaydayAllocationPage> cut = RenderPage();

        // Assert
        IReadOnlyList<string> names = cut.FindAll(".ft-allocation-line__name")
            .Select(static x => x.TextContent.Trim()).ToList();

        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Payday 1 November · £2,400.00 to share out");
            await Assert.That(cut.Markup).Contains("Your pay into Current account");

            await Assert.That(names).IsEquivalentTo(["Bills due before next payday", "Food", "What's left"],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That(cut.Markup).Contains("What's left · To Holiday saver");
            await Assert.That(cut.Markup).Contains("Budget · Stays in Current account");
            await Assert.That(cut.Markup).Contains("£1,600.00");

            await Assert.That(cut.Find("button[aria-label='Move Bills due before next payday up']")
                .HasAttribute("disabled")).IsTrue();
        }
    }

    [Test]
    public async Task MoveDown_SavesTheNewOrder()
    {
        // Arrange
        IRenderedComponent<PaydayAllocationPage> cut = RenderPage();

        // Act
        await cut.Find("button[aria-label='Move Bills due before next payday down']").ClickAsync(new MouseEventArgs());

        // Assert
        await _paydayAllocationService.Received(1).SaveAllocationAsync(
            Arg.Is<SavePaydayAllocation>(x =>
                x.AccountId == YourPaydayAllocationsTests.AccountId &&
                x.Lines.Select(static line => line.Id).SequenceEqual(new[]
                {
                    YourPaydayAllocationsTests.FoodLineId, YourPaydayAllocationsTests.BillsLineId,
                    YourPaydayAllocationsTests.RestLineId
                })),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Remove_Confirmed_SavesWithoutTheLine()
    {
        // Arrange
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<PaydayAllocationPage> cut = RenderPage();

        // Act
        Task choosing = await RowMenu.StartAsync(cut, popovers, "Food", "Remove");
        await RowMenu.ConfirmAsync(dialogs, "Remove");
        await choosing;

        // Assert
        await _paydayAllocationService.Received(1).SaveAllocationAsync(
            Arg.Is<SavePaydayAllocation>(x => x.Lines.All(static line => line.Id != YourPaydayAllocationsTests.FoodLineId) &&
                                              x.Lines.Count == 2),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task AddLine_SomewhereElse_GoesAboveWhatsLeft()
    {
        // Arrange
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<PaydayAllocationPage> cut = RenderPage();

        // Act
        Task adding = cut.FindAll("button").Single(static x => x.TextContent.Trim() == "Add line")
            .ClickAsync(new MouseEventArgs());

        await ChooseAsync(dialogs, popovers, "What it's for", "Somewhere else");
        Field(dialogs, "Name").Input("Pension top-up");
        Field(dialogs, "Amount").Input("120");

        await dialogs.FindAll("button").Single(static x => x.TextContent.Trim() == "OK")
            .ClickAsync(new MouseEventArgs());

        await adding;

        // Assert
        await _paydayAllocationService.Received(1).SaveAllocationAsync(
            Arg.Is<SavePaydayAllocation>(x =>
                x.Lines.Count == 4 &&
                x.Lines[2].Kind == AllocationLineKind.Elsewhere && x.Lines[2].Name == "Pension top-up" &&
                x.Lines[2].Amount == AllocationAmount.Fixed && x.Lines[2].Value == 120m &&
                x.Lines[2].Destination == AllocationDestination.OffFinTrack &&
                x.Lines[3].Kind == AllocationLineKind.Remainder),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task AddLine_NothingTakingWhatsLeft_OffersIt()
    {
        // Arrange
        YourPaydayAllocation allocation = YourPaydayAllocationsTests.SetUp();
        allocation.Lines.RemoveAt(2);
        _paydayAllocationService.GetAllocationAsync(Arg.Any<CancellationToken>()).Returns(allocation);
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<PaydayAllocationPage> cut = RenderPage();

        // Act
        _ = cut.FindAll("button").Single(static x => x.TextContent.Trim() == "Add line")
            .ClickAsync(new MouseEventArgs());

        IReadOnlyList<string> offered = await OfferedAsync(dialogs, popovers, "What it's for");

        // Assert
        await Assert.That(offered).Contains("What's left");
    }

    [Test]
    public async Task AddLine_AnotherTakesWhatsLeft_DoesNotOfferIt()
    {
        // Arrange
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<PaydayAllocationPage> cut = RenderPage();

        // Act
        _ = cut.FindAll("button").Single(static x => x.TextContent.Trim() == "Add line")
            .ClickAsync(new MouseEventArgs());

        IReadOnlyList<string> offered = await OfferedAsync(dialogs, popovers, "What it's for");

        // Assert
        await Assert.That(offered).DoesNotContain("What's left");
    }

    [Test]
    public async Task Render_Suggested_UseThisSavesItsLines()
    {
        // Arrange
        _paydayAllocationService.GetAllocationAsync(Arg.Any<CancellationToken>())
            .Returns(YourPaydayAllocationsTests.Suggested());

        IRenderedComponent<PaydayAllocationPage> cut = RenderPage();

        // Act
        await cut.FindAll("button").Single(static x => x.TextContent.Trim() == "Use this")
            .ClickAsync(new MouseEventArgs());

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).DoesNotContain("A suggested start");

            await _paydayAllocationService.Received(1).SaveAllocationAsync(
                Arg.Is<SavePaydayAllocation>(x =>
                    x.AccountId == YourPaydayAllocationsTests.AccountId && x.Basis == AllocationBasis.Pay &&
                    x.Lines.Count == 3),
                Arg.Any<CancellationToken>());
        }
    }

    [Test]
    public async Task Render_Suggested_ChangeSetsItUpFromAnotherAccount()
    {
        // Arrange
        _paydayAllocationService.GetAllocationAsync(Arg.Any<CancellationToken>())
            .Returns(YourPaydayAllocationsTests.Suggested());

        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<PaydayAllocationPage> cut = RenderPage();

        // Act
        Task changing = cut.FindAll("button").Single(static x => x.TextContent.Trim() == "Where it comes from")
            .ClickAsync(new MouseEventArgs());

        await ChooseAsync(dialogs, popovers, "The account it arrives in", "Holiday saver");
        await ChooseAsync(dialogs, popovers, "What's shared out", "Money moved in from another account");
        await ChooseAsync(dialogs, popovers, "The account it's moved in from", "Current account");

        await dialogs.FindAll("button").Single(static x => x.TextContent.Trim() == "OK")
            .ClickAsync(new MouseEventArgs());

        await changing;

        // Assert
        await _paydayAllocationService.Received(1).SaveAllocationAsync(
            Arg.Is<SavePaydayAllocation>(x =>
                x.AccountId == YourPaydayAllocationsTests.SaverId && x.Basis == AllocationBasis.MovedIn &&
                x.FromAccountId == YourPaydayAllocationsTests.AccountId && x.Lines.Count == 3),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Render_SuggestedWithoutPay_AsksForTheAccountFirst()
    {
        // Arrange
        _paydayAllocationService.GetAllocationAsync(Arg.Any<CancellationToken>()).Returns(new YourPaydayAllocation
        {
            Lines = [new PaydayAllocationLine { Kind = AllocationLineKind.Budget,
                TargetId = YourPaydayAllocationsTests.FoodId }]
        });

        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<PaydayAllocationPage> cut = RenderPage();
        string before = cut.Markup;

        // Act
        Task usingIt = cut.FindAll("button").Single(static x => x.TextContent.Trim() == "Use this")
            .ClickAsync(new MouseEventArgs());

        await ChooseAsync(dialogs, popovers, "The account it arrives in", "Current account");

        await dialogs.FindAll("button").Single(static x => x.TextContent.Trim() == "OK")
            .ClickAsync(new MouseEventArgs());

        await usingIt;

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(before).Contains("Your pay hasn't been found yet");
            await Assert.That(before).Contains("Food");

            await _paydayAllocationService.Received(1).SaveAllocationAsync(
                Arg.Is<SavePaydayAllocation>(x =>
                    x.AccountId == YourPaydayAllocationsTests.AccountId &&
                    x.Lines.Single().TargetId == YourPaydayAllocationsTests.FoodId),
                Arg.Any<CancellationToken>());
        }
    }

    [Test]
    public async Task Render_MoreAskedThanThereIs_SaysHowShort()
    {
        // Arrange
        using CultureScope culture = new();
        YourPaydayAllocation allocation = YourPaydayAllocationsTests.SetUp();
        AllocatedPayday payday = allocation.Payday!;
        AllocatedPaydayLine food = payday.Lines[1];

        payday.Lines[1] = new AllocatedPaydayLine
        {
            LineId = food.LineId, Kind = food.Kind, Name = food.Name, Asked = 300m, Given = 120m, ShortBy = 180m
        };

        _paydayAllocationService.GetAllocationAsync(Arg.Any<CancellationToken>()).Returns(new YourPaydayAllocation
        {
            IsSetUp = true, AccountId = allocation.AccountId, AccountName = allocation.AccountName,
            Lines = allocation.Lines,
            Payday = new AllocatedPayday
            {
                PayDay = payday.PayDay, NextPayDay = payday.NextPayDay, Amount = payday.Amount, Lines = payday.Lines,
                ShortBy = 180m
            }
        });

        // Act
        IRenderedComponent<PaydayAllocationPage> cut = RenderPage();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("£180.00 short");
            await Assert.That(cut.Markup).Contains("Short of what the lines ask");
        }
    }

    [Test]
    public async Task Render_LineForSomethingGone_SaysToChangeIt()
    {
        // Arrange
        YourPaydayAllocation allocation = YourPaydayAllocationsTests.SetUp();

        allocation.Payday!.Lines[1] = new AllocatedPaydayLine
        {
            LineId = YourPaydayAllocationsTests.FoodLineId, Kind = AllocationLineKind.Budget, IsMissing = true
        };

        _paydayAllocationService.GetAllocationAsync(Arg.Any<CancellationToken>()).Returns(allocation);

        // Act
        IRenderedComponent<PaydayAllocationPage> cut = RenderPage();

        // Assert
        await Assert.That(cut.Markup).Contains("This budget is gone, deleted or no longer shared");
    }

    [Test]
    public async Task Save_SomethingNoLongerThere_SaysSo()
    {
        // Arrange
        _paydayAllocationService.SaveAllocationAsync(Arg.Any<SavePaydayAllocation>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new NotFoundException("gone"));

        IRenderedComponent<MudSnackbarProvider> snackbars = Render<MudSnackbarProvider>();
        IRenderedComponent<PaydayAllocationPage> cut = RenderPage();

        // Act
        await cut.Find("button[aria-label='Move Food down']").ClickAsync(new MouseEventArgs());

        // Assert
        await Assert.That(snackbars.Markup)
            .Contains("An account, budget, goal or debt in it can't be used any more, choose another");
    }

    [Test]
    public async Task Delete_Confirmed_DeletesItAndShowsTheSuggestion()
    {
        // Arrange
        _paydayAllocationService.DeleteAllocationAsync(Arg.Any<CancellationToken>()).Returns(true);
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<PaydayAllocationPage> cut = RenderPage();

        _paydayAllocationService.GetAllocationAsync(Arg.Any<CancellationToken>())
            .Returns(YourPaydayAllocationsTests.Suggested());

        // Act
        await cut.Find("button[aria-label='More actions']").ClickAsync(new MouseEventArgs());

        Task deleting = popovers.WaitForElements(".mud-popover-open .mud-menu-item")
            .Single(static x => x.TextContent.Trim() == "Delete allocation").ClickAsync(new MouseEventArgs());

        await RowMenu.ConfirmAsync(dialogs, "Delete");
        await deleting;

        // Assert
        using (Assert.Multiple())
        {
            await _paydayAllocationService.Received(1).DeleteAllocationAsync(Arg.Any<CancellationToken>());
            await Assert.That(cut.Markup).Contains("A suggested start");
        }
    }

    private IRenderedComponent<PaydayAllocationPage> RenderPage() =>
        Render<PaydayAllocationPage>(p => p.AddCascadingValue(_applicationState));

    /// <summary>
    /// Opens the select labelled <paramref name="label"/> and clicks <paramref name="item"/>, as a user would.
    /// </summary>
    private static async Task ChooseAsync(IRenderedComponent<MudDialogProvider> dialogs,
        IRenderedComponent<MudPopoverProvider> popovers, string label, string item)
    {
        await OpenSelectAsync(dialogs, label);

        IElement option = popovers.WaitForElements(".mud-popover-open .mud-list-item")
            .Single(x => x.TextContent.Trim() == item);

        await option.ClickAsync(new MouseEventArgs());
    }

    /// <summary>
    /// What the select labelled <paramref name="label"/> offers.
    /// </summary>
    private static async Task<IReadOnlyList<string>> OfferedAsync(IRenderedComponent<MudDialogProvider> dialogs,
        IRenderedComponent<MudPopoverProvider> popovers, string label)
    {
        await OpenSelectAsync(dialogs, label);

        return popovers.WaitForElements(".mud-popover-open .mud-list-item")
            .Select(static x => x.TextContent.Trim()).ToList();
    }

    /// <summary>
    /// MudSelect opens as the button goes down, like a native select.
    /// </summary>
    private static Task OpenSelectAsync(IRenderedComponent<MudDialogProvider> dialogs, string label) =>
        dialogs.WaitForElements(".mud-dialog .mud-input-control")
            .Single(x => x.QuerySelector("label")?.TextContent.Trim() == label)
            .MouseDownAsync(new MouseEventArgs());

    private static IElement Field(IRenderedComponent<MudDialogProvider> dialogs, string label) =>
        dialogs.WaitForElements(".mud-dialog .mud-input-control")
            .Single(x => x.QuerySelector("label")?.TextContent.Trim() == label)
            .QuerySelector("input")!;
}
