using AngleSharp.Dom;
using Bunit;
using FinanceTracker.Client.Components.Budgets;
using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.SavingsGoals;
using FinanceTracker.Contracts.Validation;
using FluentValidation;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace FinanceTracker.Tests.Unit.Client.Budgets;

public class BudgetDialogTests : ComponentTestBase
{
    private static readonly Guid Shopping = Guid.NewGuid();
    private static readonly Dictionary<Guid, string> TagNames = new() { [Shopping] = "Shopping" };
    private static readonly Guid Joint = Guid.NewGuid();
    private static readonly Guid HolidayFund = Guid.NewGuid();
    private static readonly Dictionary<Guid, string> AccountNames = new() { [Joint] = "Joint" };

    private IRenderedComponent<MudDialogProvider> _dialogs = null!;
    private IRenderedComponent<MudPopoverProvider> _popovers = null!;
    private IDialogReference _dialog = null!;

    public BudgetDialogTests() => Services.AddScoped<IValidator<SaveBudget>, SaveBudgetValidator>();

    [Test]
    public async Task Save_FilledIn_ReturnsTheBudget()
    {
        // Arrange
        await OpenAsync(null);
        Field("Name").Input("Groceries");
        await ChooseAsync("Tags", "Shopping");
        Field("Monthly limit").Input("400");

        // Act
        Button("OK").Click();
        DialogResult? result = await _dialog.Result.WaitAsync(TestTimeouts.Wait);

        // Assert
        SaveBudget saved = (SaveBudget)result!.Data!;

        using (Assert.Multiple())
        {
            await Assert.That(saved.Name).IsEqualTo("Groceries");
            await Assert.That(saved.TagIds).IsEquivalentTo([Shopping]);
            await Assert.That(saved.MonthlyLimit).IsEqualTo(400m);
            await Assert.That(saved.RolloverMode).IsEqualTo(RolloverMode.None);
        }
    }

    [Test]
    public async Task Save_NoTagOrAccount_StaysOpenAndSaysSo()
    {
        // Arrange
        await OpenAsync(null);
        Field("Name").Input("Groceries");

        // Act
        Button("OK").Click();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_dialogs.Markup).Contains("Choose at least one tag or account");
            await Assert.That(_dialog.Result.IsCompleted).IsFalse();
        }
    }

    [Test]
    public async Task Edit_StartsFromTheBudgetAndSaysWhenTheLimitApplies()
    {
        // Arrange
        Budget budget = new()
        {
            Id = Guid.NewGuid(),
            Name = "Groceries",
            TagIds = [Shopping],
            MonthlyLimit = 400m,
            RolloverMode = RolloverMode.CarryUnderspend
        };

        // Act
        await OpenAsync(budget);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(Field("Name").GetAttribute("value")).IsEqualTo("Groceries");
            await Assert.That(_dialogs.Markup).Contains("A new limit applies from this month on");

            await Assert.That(Field("At the end of the month").GetAttribute("value"))
                .IsEqualTo("Carry over what's left");
        }
    }

    [Test]
    public async Task Edit_WithATagSinceDeleted_LeavesItOutSoItSaves()
    {
        // Arrange
        await OpenAsync(new Budget
        {
            Id = Guid.NewGuid(),
            Name = "Groceries",
            TagIds = [Shopping, Guid.NewGuid()],
            MonthlyLimit = 400m,
            RolloverMode = RolloverMode.None
        });

        // Act, a dialog that didn't close would leave the result waiting
        Button("OK").Click();
        DialogResult? result = await _dialog.Result.WaitAsync(TestTimeouts.Wait);

        // Assert
        await Assert.That(((SaveBudget)result!.Data!).TagIds).IsEquivalentTo([Shopping]);
    }

    [Test]
    public async Task Save_AnAccountWithoutTags_ReturnsTheBudget()
    {
        // Arrange
        await OpenAsync(null);
        Field("Name").Input("Joint account");
        await ChooseAsync("Accounts", "Joint");
        Field("Monthly limit").Input("1500");

        // Act
        Button("OK").Click();
        DialogResult? result = await _dialog.Result.WaitAsync(TestTimeouts.Wait);

        // Assert
        SaveBudget saved = (SaveBudget)result!.Data!;

        using (Assert.Multiple())
        {
            await Assert.That(saved.TagIds).IsEmpty();
            await Assert.That(saved.AccountIds).IsEquivalentTo([Joint]);
        }
    }

    [Test]
    public async Task Save_AnAccountCountingMoneyMovedOut_ReturnsIt()
    {
        // Arrange, the option only shows once an account is chosen
        await OpenAsync(null);
        Field("Name").Input("Joint account");
        bool shownBefore = _dialogs.Markup.Contains("Count money moved out to other accounts");
        await ChooseAsync("Accounts", "Joint");
        Field("Monthly limit").Input("1500");
        await _dialogs.InvokeAsync(() => _dialogs.Find(".ft-budget-form__transfers input[type=checkbox]").Change(true));

        // Act
        Button("OK").Click();
        DialogResult? result = await _dialog.Result.WaitAsync(TestTimeouts.Wait);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(shownBefore).IsFalse();
            await Assert.That(((SaveBudget)result!.Data!).CountsTransfersOut).IsTrue();
        }
    }

    [Test]
    public async Task Edit_WithAnAccountSinceRemoved_LeavesItOutSoItSaves()
    {
        // Arrange
        await OpenAsync(new Budget
        {
            Id = Guid.NewGuid(),
            Name = "Joint account",
            AccountIds = [Joint, Guid.NewGuid()],
            MonthlyLimit = 1500m,
            RolloverMode = RolloverMode.None
        });

        // Act, a dialog that didn't close would leave the result waiting
        Button("OK").Click();
        DialogResult? result = await _dialog.Result.WaitAsync(TestTimeouts.Wait);

        // Assert
        await Assert.That(((SaveBudget)result!.Data!).AccountIds).IsEquivalentTo([Joint]);
    }

    [Test]
    public async Task OneOff_AsksForItsDaysAndTotal_InPlaceOfTheMonthlyLimit()
    {
        // Arrange
        await OpenAsync(null);

        // Act
        await ChooseOneOffAsync();

        // Assert
        List<string?> labels = Labels();

        using (Assert.Multiple())
        {
            await Assert.That(labels).Contains("First day");
            await Assert.That(labels).Contains("Last day");
            await Assert.That(labels).Contains("Total");
            await Assert.That(labels).DoesNotContain("Monthly limit");
            await Assert.That(labels).DoesNotContain("At the end of the month");
        }
    }

    [Test]
    public async Task OneOff_SavedWithoutDays_StaysOpenAndAsksForThem()
    {
        // Arrange
        await OpenAsync(null);
        await ChooseOneOffAsync();
        Field("Name").Input("Spain");
        await ChooseAsync("Tags", "Shopping");

        // Act
        Button("OK").Click();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_dialogs.Markup).Contains("Choose its first day");
            await Assert.That(_dialogs.Markup).Contains("Choose its last day");
            await Assert.That(_dialog.Result.IsCompleted).IsFalse();
        }
    }

    [Test]
    public async Task EditOneOff_KeepsItsDays_AndReturnsTheNewTotal()
    {
        // Arrange
        Budget trip = Trip();
        await OpenAsync(trip);
        Field("Total").Input("1650");

        // Act
        Button("OK").Click();
        DialogResult? result = await _dialog.Result.WaitAsync(TestTimeouts.Wait);

        // Assert
        OneOffBudget saved = ((SaveBudget)result!.Data!).OneOff!;

        using (Assert.Multiple())
        {
            await Assert.That(saved.Total).IsEqualTo(1650m);
            await Assert.That(saved.StartsOn).IsEqualTo(trip.OneOff!.StartsOn);
            await Assert.That(saved.EndsOn).IsEqualTo(trip.OneOff.EndsOn);
            await Assert.That(saved.CountsFrom).IsEqualTo(trip.OneOff.CountsFrom);
            await Assert.That(saved.KeepsOutOfMonthly).IsTrue();
            await Assert.That(trip.OneOff.Total).IsEqualTo(1500m);
        }
    }

    [Test]
    public async Task EditOneOff_Ended_OnlyItsNameAndTotalCanChange()
    {
        // Act
        await OpenAsync(Trip(), hasEnded: true);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_dialogs.Markup).Contains("only its name and total can change");
            await Assert.That(Field("Name").HasAttribute("disabled")).IsFalse();
            await Assert.That(Field("Total").HasAttribute("disabled")).IsFalse();
            await Assert.That(Field("Tags").HasAttribute("disabled")).IsTrue();
            await Assert.That(Field("First day").HasAttribute("disabled")).IsTrue();
            await Assert.That(Field("Last day").HasAttribute("disabled")).IsTrue();
        }
    }

    [Test]
    [Arguments("Holiday fund", false)]
    [Arguments("Create a new goal", true)]
    public async Task EditOneOff_GoalChosen_IsReturned(string choice, bool makesOne)
    {
        // Arrange
        await OpenAsync(Trip());

        // Act
        await ChooseAsync("Savings goal", choice);
        string markup = _dialogs.Markup;
        Button("OK").Click();
        DialogResult? result = await _dialog.Result.WaitAsync(TestTimeouts.Wait);

        // Assert
        SaveBudget saved = (SaveBudget)result!.Data!;

        using (Assert.Multiple())
        {
            await Assert.That(markup).Contains("the total by the first day");
            await Assert.That(saved.CreateSavingsGoal).IsEqualTo(makesOne);
            await Assert.That(saved.SavingsGoalId).IsEqualTo(makesOne ? null : HolidayFund);
        }
    }

    [Test]
    public async Task EditOneOff_AlreadyStartedWithoutAGoal_DoesntOfferOne()
    {
        // Act
        await OpenAsync(Trip(), today: new DateOnly(2026, 6, 3));

        // Assert
        await Assert.That(Labels()).DoesNotContain("Savings goal");
    }

    private static Budget Trip() => new()
    {
        Id = Guid.NewGuid(),
        Name = "Spain",
        TagIds = [Shopping],
        OneOff = new OneOffBudget
        {
            StartsOn = new DateOnly(2026, 6, 1),
            EndsOn = new DateOnly(2026, 6, 14),
            CountsFrom = new DateOnly(2026, 2, 1),
            Total = 1500m,
            KeepsOutOfMonthly = true
        }
    };

    private Task ChooseOneOffAsync() => _dialogs.InvokeAsync(() => _dialogs.FindAll(".mud-toggle-item")
        .Single(static x => x.TextContent.Trim() == "One-off").Click());

    private List<string?> Labels() =>
        _dialogs.FindAll(".mud-input-control label").Select(static x => (string?)x.TextContent.Trim()).ToList();

    private async Task OpenAsync(Budget? budget, bool hasEnded = false, DateOnly? today = null)
    {
        _popovers = Render<MudPopoverProvider>();
        _dialogs = Render<MudDialogProvider>();
        IDialogService dialogService = Services.GetRequiredService<IDialogService>();
        DialogParameters<BudgetDialog> parameters = new()
        {
            { x => x.Budget, budget },
            { x => x.TagNames, TagNames },
            { x => x.AccountNames, AccountNames },
            { x => x.HasEnded, hasEnded },
            { x => x.Goals, [new SavingsGoal { Id = HolidayFund, Name = "Holiday fund" }] },
            { x => x.Today, today ?? new DateOnly(2026, 3, 15) }
        };

        _dialog = await _dialogs.InvokeAsync(() => dialogService.ShowAsync<BudgetDialog>(null, parameters));
    }

    /// <summary>
    /// Opens the select labelled <paramref name="label"/> and clicks <paramref name="item"/>, as a user would.
    /// </summary>
    private async Task ChooseAsync(string label, string item)
    {
        IElement select = _dialogs.FindAll(".mud-input-control")
            .Single(x => x.QuerySelector("label")?.TextContent.Trim() == label);

        await select.MouseDownAsync(new MouseEventArgs());

        IElement option = _popovers.WaitForElements(".mud-popover-open .mud-list-item")
            .Single(x => x.TextContent.Trim() == item);

        await option.ClickAsync(new MouseEventArgs());
    }

    private IElement Field(string label) =>
        _dialogs.FindAll(".mud-input-control")
            .Single(x => x.QuerySelector("label")?.TextContent.Trim() == label)
            .QuerySelector("input")!;

    private IElement Button(string text) =>
        _dialogs.FindAll("button").Single(x => x.TextContent.Trim() == text);
}
