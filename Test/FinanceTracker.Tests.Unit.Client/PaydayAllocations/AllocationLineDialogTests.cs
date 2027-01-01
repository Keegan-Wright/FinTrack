using AngleSharp.Dom;
using Bunit;
using FinanceTracker.Client.Components.PaydayAllocations;
using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Contracts.Validation;
using FluentValidation;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace FinanceTracker.Tests.Unit.Client.PaydayAllocations;

public class AllocationLineDialogTests : ComponentTestBase
{
    private IRenderedComponent<MudDialogProvider> _dialogs = null!;
    private IRenderedComponent<MudPopoverProvider> _popovers = null!;
    private IDialogReference _dialog = null!;

    public AllocationLineDialogTests() =>
        Services.AddScoped<IValidator<PaydayAllocationLine>, PaydayAllocationLineValidator>();

    [Test]
    public async Task Save_GoalWithItsOwnAccount_MovesTheMoneyThere()
    {
        // Arrange
        Guid holidayId = Guid.NewGuid();
        PaydayAllocationChoices choices = YourPaydayAllocationsTests.Choices();

        choices.SavingsGoals.Add(new PaydayAllocationChoice
            { Id = holidayId, Name = "Holiday", AccountId = YourPaydayAllocationsTests.SaverId });

        await OpenAsync(null, choices);
        await ChooseAsync("What it's for", "Savings goal");
        await ChooseAsync("Savings goal", "Holiday");

        // Act
        Button("OK").Click();
        DialogResult? result = await _dialog.Result.WaitAsync(TestTimeouts.Wait);

        // Assert
        PaydayAllocationLine line = (PaydayAllocationLine)result!.Data!;

        using (Assert.Multiple())
        {
            await Assert.That(line.Kind).IsEqualTo(AllocationLineKind.SavingsGoal);
            await Assert.That(line.TargetId).IsEqualTo(holidayId);
            await Assert.That(line.Destination).IsEqualTo(AllocationDestination.Account);
            await Assert.That(line.DestinationAccountId).IsEqualTo(YourPaydayAllocationsTests.SaverId);
            await Assert.That(line.Amount).IsEqualTo(AllocationAmount.Suggested);
        }
    }

    [Test]
    public async Task Save_SomewhereElseWithoutAName_StaysOpenAndSaysSo()
    {
        // Arrange
        await OpenAsync(null, YourPaydayAllocationsTests.Choices());
        await ChooseAsync("What it's for", "Somewhere else");
        Field("Amount").Input("50");

        // Act
        Button("OK").Click();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_dialogs.Markup).Contains("Name where the money goes");
            await Assert.That(_dialog.Result.IsCompleted).IsFalse();
        }
    }

    [Test]
    public async Task Save_SomewhereElseIntoAnAsset_KeepsTheAsset()
    {
        // Arrange
        Guid pensionId = Guid.NewGuid();
        PaydayAllocationChoices choices = YourPaydayAllocationsTests.Choices();
        choices.Assets.Add(new PaydayAllocationChoice { Id = pensionId, Name = "Pension" });
        await OpenAsync(null, choices);
        await ChooseAsync("What it's for", "Somewhere else");
        Field("Name").Input("Pension top-up");
        Field("Amount").Input("200");
        await ChooseAsync("Into an asset", "Pension");

        // Act
        Button("OK").Click();
        DialogResult? result = await _dialog.Result.WaitAsync(TestTimeouts.Wait);

        // Assert
        PaydayAllocationLine line = (PaydayAllocationLine)result!.Data!;

        using (Assert.Multiple())
        {
            await Assert.That(line.Kind).IsEqualTo(AllocationLineKind.Elsewhere);
            await Assert.That(line.TargetId).IsEqualTo(pensionId);
            await Assert.That(line.Name).IsEqualTo("Pension top-up");
        }
    }

    [Test]
    public async Task SomewhereElse_NoAssets_SaysWhereToAddOne()
    {
        // Arrange
        await OpenAsync(null, YourPaydayAllocationsTests.Choices());

        // Act
        await ChooseAsync("What it's for", "Somewhere else");

        // Assert
        await Assert.That(_dialogs.Markup)
            .Contains("Add one on Assets, e.g. a pension, to add this to its value each payday");
    }

    [Test]
    public async Task Destinations_LeaveOutTheAccountTheMoneyArrivesIn()
    {
        // Arrange
        await OpenAsync(null, YourPaydayAllocationsTests.Choices());
        await ChooseAsync("Where the money goes", "Another of your accounts");

        // Act
        await OpenSelectAsync("Account");

        // Assert, and says where it went
        IReadOnlyList<string> offered = _popovers.WaitForElements(".mud-popover-open .mud-list-item")
            .Select(static x => x.TextContent.Trim()).ToList();

        using (Assert.Multiple())
        {
            await Assert.That(offered).IsEquivalentTo(["Holiday saver"]);

            await Assert.That(_dialogs.Markup)
                .Contains("To keep it in Current account, choose Stays in Current account");
        }
    }

    [Test]
    public async Task Save_Existing_KeepsItsId()
    {
        // Arrange
        PaydayAllocationLine food = YourPaydayAllocationsTests.SetUp().Lines[1];
        await OpenAsync(food, YourPaydayAllocationsTests.Choices());
        await ChooseAsync("How much", "A percentage");
        Field("Percentage").Input("50");

        // Act
        Button("OK").Click();
        DialogResult? result = await _dialog.Result.WaitAsync(TestTimeouts.Wait);

        // Assert
        PaydayAllocationLine line = (PaydayAllocationLine)result!.Data!;

        using (Assert.Multiple())
        {
            await Assert.That(line.Id).IsEqualTo(YourPaydayAllocationsTests.FoodLineId);
            await Assert.That(line.TargetId).IsEqualTo(YourPaydayAllocationsTests.FoodId);
            await Assert.That(line.Amount).IsEqualTo(AllocationAmount.Percent);
            await Assert.That(line.Value).IsEqualTo(50m);
        }
    }

    private async Task OpenAsync(PaydayAllocationLine? line, PaydayAllocationChoices choices)
    {
        _popovers = Render<MudPopoverProvider>();
        _dialogs = Render<MudDialogProvider>();
        IDialogService dialogService = Services.GetRequiredService<IDialogService>();
        DialogParameters<AllocationLineDialog> parameters = new()
        {
            { x => x.Line, line },
            { x => x.Choices, choices },
            { x => x.AccountId, YourPaydayAllocationsTests.AccountId },
            { x => x.AccountName, "Current account" },
            { x => x.CanTakeWhatsLeft, true }
        };

        _dialog = await _dialogs.InvokeAsync(() => dialogService.ShowAsync<AllocationLineDialog>(null, parameters));
    }

    /// <summary>
    /// Opens the select labelled <paramref name="label"/> and clicks <paramref name="item"/>, as a user would.
    /// </summary>
    private async Task ChooseAsync(string label, string item)
    {
        await OpenSelectAsync(label);

        IElement option = _popovers.WaitForElements(".mud-popover-open .mud-list-item")
            .Single(x => x.TextContent.Trim() == item);

        await option.ClickAsync(new MouseEventArgs());
    }

    /// <summary>
    /// MudSelect opens as the button goes down, like a native select.
    /// </summary>
    private Task OpenSelectAsync(string label) =>
        _dialogs.FindAll(".mud-input-control")
            .Single(x => x.QuerySelector("label")?.TextContent.Trim() == label)
            .MouseDownAsync(new MouseEventArgs());

    private IElement Field(string label) =>
        _dialogs.FindAll(".mud-input-control")
            .Single(x => x.QuerySelector("label")?.TextContent.Trim() == label)
            .QuerySelector("input")!;

    private IElement Button(string text) =>
        _dialogs.FindAll("button").Single(x => x.TextContent.Trim() == text);
}
