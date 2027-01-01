using Bunit;
using FinanceTracker.Client.Common;
using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.Classifications;
using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Contracts.PayPeriods;
using FinanceTracker.Contracts.SavingsGoals;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Validation;
using FinanceTracker.Tests.Unit.Client.PaydayAllocations;
using FinanceTracker.Tests.Unit.Client.PayPeriods;
using FluentValidation;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NSubstitute;
using BudgetsPage = FinanceTracker.Client.Pages.Money.Budgets;

namespace FinanceTracker.Tests.Unit.Client.Budgets;

public class BudgetsPageTests : ComponentTestBase
{
    private static readonly DateTime Now = new(2026, 3, 15, 12, 0, 0, DateTimeKind.Utc);

    private readonly IBudgetsService _budgetsService = Substitute.For<IBudgetsService>();
    private readonly IPayPeriodsService _payPeriodsService = Substitute.For<IPayPeriodsService>();

    private readonly IPaydayAllocationService _paydayAllocationService =
        Substitute.For<IPaydayAllocationService>();
    private readonly ApplicationState _applicationState = new();

    public BudgetsPageTests()
    {
        AddBunitPersistentComponentState();
        IClassificationService classificationService = Substitute.For<IClassificationService>();

        classificationService.GetAllCustomClassificationsAsync(Arg.Any<CancellationToken>())
            .Returns(AsyncEnumerable.Empty<Classification>());

        ISavingsGoalsService savingsGoalsService = Substitute.For<ISavingsGoalsService>();

        savingsGoalsService.GetSavingsGoalsAsync(Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<SavingsGoal>());

        Services.AddSingleton(savingsGoalsService);
        Services.AddSingleton(_budgetsService);
        Services.AddSingleton(_payPeriodsService);
        _paydayAllocationService.GetAllocationAsync(Arg.Any<CancellationToken>()).Returns(new YourPaydayAllocation());
        Services.AddSingleton(_paydayAllocationService);
        _payPeriodsService.GetYourPayAsync(Arg.Any<CancellationToken>()).Returns(YourPays.NoneYet(2026, 3));
        Services.AddSingleton(classificationService);
        Services.AddSingleton<TimeProvider>(new FixedTimeProvider(Now));
        Services.AddSingleton<IValidator<MoveBudgetMoney>>(new MoveBudgetMoneyValidator());

        _budgetsService.GetBudgetsAsync(Arg.Any<CancellationToken>()).Returns(AsyncEnumerable.Empty<Budget>());

        _budgetsService.GetOneOffBudgetsAsync(Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<Budget>());

        _budgetsService.GetOneOffStatusesAsync(Arg.Any<CancellationToken>()).Returns([]);

        _budgetsService.GetAccountsAsync(Arg.Any<CancellationToken>())
            .Returns(AsyncEnumerable.Empty<BudgetAccount>());

        _budgetsService.GetMonthAsync(2026, 3, Arg.Any<CancellationToken>()).Returns(Overview(3, current: true));
        _budgetsService.GetMonthAsync(2026, 2, Arg.Any<CancellationToken>()).Returns(Overview(2, current: false));
    }

    [Test]
    public async Task Render_ThisMonth_ShowsTheBudgetsAndWhatsUnbudgeted()
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        IRenderedComponent<BudgetsPage> cut = RenderPage();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("March 2026");
            await Assert.That(cut.Markup).Contains("Groceries");
            await Assert.That(cut.Markup).Contains("Spent with no budget");
            await Assert.That(cut.FindAll("[aria-label='Actions for Groceries']")).Count().IsEqualTo(1);
        }
    }

    [Test]
    public async Task Render_PaydayAllocationSetUp_SaysWhatsLeftToAssignThisMonthOnly()
    {
        // Arrange, £2,400 in, £800 to bills and food, £1,600 to what's left
        using CultureScope culture = new();

        _paydayAllocationService.GetAllocationAsync(Arg.Any<CancellationToken>())
            .Returns(YourPaydayAllocationsTests.SetUp());

        IRenderedComponent<BudgetsPage> cut = RenderPage();
        string thisMonth = cut.Markup;

        // Act
        cut.Find("button[aria-label='Previous month']").Click();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(thisMonth)
                .Contains("£2,400.00 coming in this payday, £800.00 assigned, £1,600.00 left to assign.");

            await Assert.That(cut.Markup).DoesNotContain("coming in this payday");
        }
    }

    [Test]
    public async Task Render_NoPaydayAllocation_SaysNothingAboutIt()
    {
        // Act
        IRenderedComponent<BudgetsPage> cut = RenderPage();

        // Assert
        await Assert.That(cut.Markup).DoesNotContain("coming in this payday");
    }

    [Test]
    public async Task PreviousMonth_ShowsItAsItEnded()
    {
        // Arrange
        using CultureScope culture = new();
        IRenderedComponent<BudgetsPage> cut = RenderPage();

        // Act
        cut.Find("button[aria-label='Previous month']").Click();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("February 2026");
            await Assert.That(cut.Markup).Contains("As it ended");
            await Assert.That(cut.FindAll("[aria-label='Actions for Groceries']")).IsEmpty();
        }
    }

    [Test]
    public async Task NoBudgets_SaysHowToStart()
    {
        // Arrange
        _budgetsService.GetMonthAsync(2026, 3, Arg.Any<CancellationToken>())
            .Returns(new BudgetMonthOverview { Month = new DateOnly(2026, 3, 1), IsCurrent = true });

        // Act
        IRenderedComponent<BudgetsPage> cut = RenderPage();

        // Assert
        await Assert.That(cut.Markup).Contains("No budgets yet");
    }

    [Test]
    public async Task Synced_RefreshesTheMonthShown()
    {
        // Arrange
        using CultureScope culture = new();
        IRenderedComponent<BudgetsPage> cut = RenderPage();
        await cut.InvokeAsync(() => cut.Find("button[aria-label='Previous month']").Click());
        cut.WaitForState(() => cut.Markup.Contains("February 2026"));

        // Act
        await cut.InvokeAsync(_applicationState.NotifySyncedAsync);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("February 2026");
            await _budgetsService.Received(2).GetMonthAsync(2026, 2, Arg.Any<CancellationToken>());
            await _budgetsService.Received(1).GetMonthAsync(2026, 3, Arg.Any<CancellationToken>());
        }
    }

    [Test]
    public async Task Render_PayPickedUp_OpensOnThePayPeriodWithItsDates()
    {
        // Arrange
        using CultureScope culture = new();
        PaidFromPayToPay();

        // Act
        IRenderedComponent<BudgetsPage> cut = RenderPage();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("November 2026");
            await Assert.That(cut.Markup).Contains("30 Oct – 29 Nov");
            await Assert.That(cut.Markup).Contains("From pay to pay: ACME LTD");
        }
    }

    [Test]
    public async Task UseCalendarMonths_TurnsPayPeriodsOffAndShowsTheMonthAgain()
    {
        // Arrange
        using CultureScope culture = new();
        PaidFromPayToPay();
        _payPeriodsService.TurnOffAsync(Arg.Any<CancellationToken>()).Returns(YourPays.FromPayToPay(off: true));
        Render<MudSnackbarProvider>();
        IRenderedComponent<BudgetsPage> cut = RenderPage();

        // Act
        await cut.InvokeAsync(() => cut.FindAll("button")
            .Single(static x => x.TextContent.Trim() == "Use calendar months").Click());

        // Assert
        cut.WaitForState(() => cut.Markup.Contains("Use pay periods"));

        using (Assert.Multiple())
        {
            await _payPeriodsService.Received(1).TurnOffAsync(Arg.Any<CancellationToken>());
            await _budgetsService.Received(2).GetMonthAsync(2026, 11, Arg.Any<CancellationToken>());
            await Assert.That(cut.Markup).DoesNotContain("30 Oct – 29 Nov");
        }
    }

    [Test]
    public async Task ChooseAnotherIncome_SavesTheOneChosen()
    {
        // Arrange
        PaidFromPayToPay();
        YourPay pay = YourPays.FromPayToPay();

        _payPeriodsService.GetIncomesAsync(Arg.Any<CancellationToken>())
            .Returns(_ => new[] { pay.Pay! }.ToAsyncEnumerable());

        _payPeriodsService.ChooseAsync(Arg.Any<ChooseIncome>(), Arg.Any<CancellationToken>()).Returns(pay);
        Render<MudPopoverProvider>();
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        Render<MudSnackbarProvider>();
        IRenderedComponent<BudgetsPage> cut = RenderPage();

        // Act
        await cut.InvokeAsync(() => cut.FindAll("button")
            .Single(static x => x.TextContent.Trim() == "Choose another income").Click());

        await dialogs.WaitForElements("button").Single(static x => x.TextContent.Trim() == "OK")
            .ClickAsync(new MouseEventArgs());

        // Assert
        cut.WaitForAssertion(() => _payPeriodsService.Received(1).ChooseAsync(
            Arg.Is<ChooseIncome>(x => x.Key == "ACMELTD"), Arg.Any<CancellationToken>()));

        await Assert.That(cut.Markup).Contains("From pay to pay: ACME LTD");
    }

    [Test]
    public async Task CoverFrom_MovesTheOverspendFromTheBudgetWithMostLeft()
    {
        // Arrange
        using CultureScope culture = new();
        BudgetMonthOverview overview = TwoBudgets(groceriesRemaining: -30m);
        _budgetsService.GetMonthAsync(2026, 3, Arg.Any<CancellationToken>()).Returns(overview);
        Render<MudPopoverProvider>();
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<MudSnackbarProvider> snackbars = Render<MudSnackbarProvider>();
        IRenderedComponent<BudgetsPage> cut = RenderPage();

        // Act
        await cut.InvokeAsync(() => cut.Find("[aria-label='Cover from another budget for Groceries']")
            .Click());

        await dialogs.WaitForElements("button").Single(static x => x.TextContent.Trim() == "OK")
            .ClickAsync(new MouseEventArgs());

        // Assert
        cut.WaitForAssertion(() => _budgetsService.Received(1).MoveMoneyAsync(
            Arg.Is<MoveBudgetMoney>(x => x.FromBudgetId == overview.Budgets[1].BudgetId &&
                                         x.ToBudgetId == overview.Budgets[0].BudgetId && x.Amount == 30m),
            Arg.Any<CancellationToken>()));

        await Assert.That(snackbars.Markup).Contains("Money moved to Groceries");
    }

    [Test]
    public async Task Render_NotOverspent_OffersNoCover()
    {
        // Arrange
        _budgetsService.GetMonthAsync(2026, 3, Arg.Any<CancellationToken>())
            .Returns(TwoBudgets(groceriesRemaining: 30m));

        // Act
        IRenderedComponent<BudgetsPage> cut = RenderPage();

        // Assert
        await Assert.That(cut.FindAll("button").Select(static x => x.TextContent.Trim())).DoesNotContain("Cover from");
    }

    [Test]
    public async Task Render_OnlyOneBudget_OffersNoMove()
    {
        // Arrange
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<BudgetsPage> cut = RenderPage();

        // Act
        IReadOnlyList<(string Text, bool Disabled)> items = await RowMenu.ItemsAsync(cut, popovers, "Groceries");

        // Assert
        await Assert.That(items.Select(static x => x.Text)).DoesNotContain("Move money");
    }

    [Test]
    public async Task Undo_Confirmed_UndoesTheMoveAndShowsTheMonthAgain()
    {
        // Arrange
        using CultureScope culture = new();
        BudgetMonthOverview overview = TwoBudgets(groceriesRemaining: 0m);
        BudgetMove move = Moved(overview, canUndo: true);
        overview.Moves.Add(move);
        _budgetsService.GetMonthAsync(2026, 3, Arg.Any<CancellationToken>()).Returns(overview);
        Render<MudPopoverProvider>();
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<MudSnackbarProvider> snackbars = Render<MudSnackbarProvider>();
        IRenderedComponent<BudgetsPage> cut = RenderPage();

        // Act
        await cut.InvokeAsync(() => cut.Find("[aria-label='Undo Fun to Groceries']").Click());
        await RowMenu.ConfirmAsync(dialogs, "Undo");

        // Assert
        cut.WaitForAssertion(() => _budgetsService.Received(1).UndoMoveAsync(move.Id, Arg.Any<CancellationToken>()));
        await Assert.That(snackbars.Markup).Contains("Move undone");
    }

    [Test]
    public async Task Render_AMoveThatCantBeUndone_ListsItWithoutUndo()
    {
        // Arrange
        using CultureScope culture = new();
        BudgetMonthOverview overview = TwoBudgets(groceriesRemaining: 0m);
        overview.Moves.Add(Moved(overview, canUndo: false));
        _budgetsService.GetMonthAsync(2026, 3, Arg.Any<CancellationToken>()).Returns(overview);

        // Act
        IRenderedComponent<BudgetsPage> cut = RenderPage();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Money moved");
            await Assert.That(cut.Markup).Contains("Fun to Groceries");
            await Assert.That(cut.Markup).Contains("Food shop ran over");
            await Assert.That(cut.FindAll("[aria-label='Undo Fun to Groceries']")).IsEmpty();
        }
    }

    [Test]
    public async Task Render_NoOneOffs_HasNoSectionForThem()
    {
        // Act
        IRenderedComponent<BudgetsPage> cut = RenderPage();

        // Assert
        await Assert.That(cut.Markup).DoesNotContain("Trips and projects");
    }

    [Test]
    public async Task Render_OneOffs_ListsEndedOnesApart()
    {
        // Arrange
        using CultureScope culture = new();

        _budgetsService.GetOneOffStatusesAsync(Arg.Any<CancellationToken>()).Returns(
        [
            OneOff("Spain", OneOffBudgetState.Running, new DateOnly(2026, 3, 10), new DateOnly(2026, 3, 20)),
            OneOff("Wales", OneOffBudgetState.Ended, new DateOnly(2026, 1, 2), new DateOnly(2026, 1, 4))
        ]);

        // Act
        IRenderedComponent<BudgetsPage> cut = RenderPage();

        // Assert
        AngleSharp.Dom.IElement ended = cut.Find("details.one-off-budgets__ended");

        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Trips and projects");
            await Assert.That(ended.HasAttribute("open")).IsFalse();
            await Assert.That(ended.QuerySelector("summary")!.TextContent).IsEqualTo("Ended (1)");
            await Assert.That(ended.TextContent).Contains("Wales");
            await Assert.That(ended.TextContent).DoesNotContain("Spain");
        }
    }

    [Test]
    public async Task DeleteOneOff_Confirmed_DeletesItAndLoadsThemAgain()
    {
        // Arrange
        OneOffBudgetStatus spain = OneOff("Spain", OneOffBudgetState.Running, new DateOnly(2026, 3, 10),
            new DateOnly(2026, 3, 20));

        List<OneOffBudgetStatus> noneLeft = [];
        _budgetsService.GetOneOffStatusesAsync(Arg.Any<CancellationToken>()).Returns([spain], noneLeft);
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        Render<MudSnackbarProvider>();
        IRenderedComponent<BudgetsPage> cut = RenderPage();

        // Act
        Task choosing = await RowMenu.StartAsync(cut, popovers, "Spain", "Delete");
        await RowMenu.ConfirmAsync(dialogs, "Delete");
        await choosing;

        // Assert
        cut.WaitForState(() => !cut.Markup.Contains("Trips and projects"));
        await _budgetsService.Received(1).DeleteBudgetAsync(spain.BudgetId, Arg.Any<CancellationToken>());
    }

    private static OneOffBudgetStatus OneOff(string name, OneOffBudgetState state, DateOnly startsOn,
        DateOnly endsOn) => new()
    {
        BudgetId = Guid.NewGuid(),
        Name = name,
        State = state,
        StartsOn = startsOn,
        EndsOn = endsOn,
        CountsFrom = startsOn,
        Total = 500m,
        Spent = 100m,
        Remaining = 400m,
        OnPace = true
    };

    private void PaidFromPayToPay()
    {
        _payPeriodsService.GetYourPayAsync(Arg.Any<CancellationToken>()).Returns(YourPays.FromPayToPay());

        _budgetsService.GetMonthAsync(2026, 11, Arg.Any<CancellationToken>()).Returns(new BudgetMonthOverview
        {
            Month = new DateOnly(2026, 11, 1),
            Start = new DateOnly(2026, 10, 30),
            End = new DateOnly(2026, 11, 29),
            IsCurrent = true
        });
    }

    private IRenderedComponent<BudgetsPage> RenderPage() =>
        Render<BudgetsPage>(p => p.AddCascadingValue(_applicationState));

    private static BudgetMonthOverview Overview(int month, bool current) => new()
    {
        Month = new DateOnly(2026, month, 1),
        IsCurrent = current,
        Unbudgeted = 25m,
        Budgets =
        [
            new BudgetStatus
            {
                BudgetId = Guid.NewGuid(),
                Name = "Groceries",
                Limit = 400m,
                Available = 400m,
                Spent = 120m,
                Remaining = 280m,
                ExpectedByNow = 190m,
                OnPace = true
            }
        ]
    };

    /// <summary>
    /// Groceries with <paramref name="groceriesRemaining"/> left, and Fun with £50 left, both £100 a month.
    /// </summary>
    private static BudgetMonthOverview TwoBudgets(decimal groceriesRemaining) => new()
    {
        Month = new DateOnly(2026, 3, 1),
        IsCurrent = true,
        Budgets =
        [
            new BudgetStatus
            {
                BudgetId = Guid.NewGuid(), Name = "Groceries", Limit = 100m, Available = 100m,
                Spent = 100m - groceriesRemaining, Remaining = groceriesRemaining, OnPace = true
            },
            new BudgetStatus
            {
                BudgetId = Guid.NewGuid(), Name = "Fun", Limit = 100m, Available = 100m, Spent = 50m,
                Remaining = 50m, OnPace = true
            }
        ]
    };

    /// <summary>
    /// £30 moved from Fun to Groceries.
    /// </summary>
    private static BudgetMove Moved(BudgetMonthOverview overview, bool canUndo) => new()
    {
        Id = Guid.NewGuid(),
        Month = overview.Month,
        FromBudgetId = overview.Budgets[1].BudgetId,
        FromBudgetName = "Fun",
        ToBudgetId = overview.Budgets[0].BudgetId,
        ToBudgetName = "Groceries",
        Amount = 30m,
        Note = "Food shop ran over",
        MovedAt = Now,
        CanUndo = canUndo
    };
}
