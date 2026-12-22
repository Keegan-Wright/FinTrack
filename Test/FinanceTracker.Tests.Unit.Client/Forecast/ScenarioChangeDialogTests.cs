using AngleSharp.Dom;
using Bunit;
using FinanceTracker.Client.Components.Forecast;
using FinanceTracker.Contracts.Forecasting;
using FinanceTracker.Contracts.Validation;
using FluentValidation;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace FinanceTracker.Tests.Unit.Client.Forecast;

public class ScenarioChangeDialogTests : ComponentTestBase
{
    private static readonly Guid PhoneId = Guid.NewGuid();
    private static readonly Guid HolidayId = Guid.NewGuid();

    private IRenderedComponent<MudDialogProvider> _dialogs = null!;
    private IRenderedComponent<MudPopoverProvider> _popovers = null!;
    private IDialogReference _dialog = null!;

    public ScenarioChangeDialogTests() =>
        Services.AddScoped<IValidator<ScenarioChange>, ScenarioChangeValidator>();

    [Test]
    public async Task Save_CancelABill_KeepsTheBillAndItsName()
    {
        // Arrange, cancelling a bill is offered first
        await OpenAsync(null, Choices());
        await ChooseAsync("Bill", "Phone");

        // Act
        Button("OK").Click();
        DialogResult? result = await _dialog.Result.WaitAsync(TestTimeouts.Wait);

        // Assert
        ScenarioChange change = (ScenarioChange)result!.Data!;

        using (Assert.Multiple())
        {
            await Assert.That(change.Kind).IsEqualTo(ScenarioChangeKind.CancelBill);
            await Assert.That(change.TargetId).IsEqualTo(PhoneId);
            await Assert.That(change.Name).IsEqualTo("Phone");
        }
    }

    [Test]
    public async Task Save_MoreToAGoal_KeepsTheAmountAndGoal()
    {
        // Arrange
        await OpenAsync(null, Choices());
        await ChooseAsync("What if", "Put more towards a savings goal");
        await ChooseAsync("Savings goal", "Holiday");
        Field("More each month").Input("75");

        // Act
        Button("OK").Click();
        DialogResult? result = await _dialog.Result.WaitAsync(TestTimeouts.Wait);

        // Assert
        ScenarioChange change = (ScenarioChange)result!.Data!;

        using (Assert.Multiple())
        {
            await Assert.That(change.Kind).IsEqualTo(ScenarioChangeKind.MoreToGoal);
            await Assert.That(change.TargetId).IsEqualTo(HolidayId);
            await Assert.That(change.Amount).IsEqualTo(75m);
            await Assert.That(change.Name).IsEqualTo("Holiday");
        }
    }

    [Test]
    public async Task Save_TakeALoan_KeepsWhatsBorrowedAndHowItsRepaid()
    {
        // Arrange
        await OpenAsync(null, Choices());
        await ChooseAsync("What if", "Take out a loan");
        Field("What it's for").Input("Car loan");
        Field("Borrowing").Input("5000");
        Field("Repayment each month").Input("250");
        Field("For how many months").Input("24");

        // Act
        Button("OK").Click();
        DialogResult? result = await _dialog.Result.WaitAsync(TestTimeouts.Wait);

        // Assert
        ScenarioChange change = (ScenarioChange)result!.Data!;

        using (Assert.Multiple())
        {
            await Assert.That(change.Kind).IsEqualTo(ScenarioChangeKind.TakeLoan);
            await Assert.That(change.Amount).IsEqualTo(5_000m);
            await Assert.That(change.Repayment).IsEqualTo(250m);
            await Assert.That(change.Months).IsEqualTo(24);
            await Assert.That(change.ArrivesInAccount).IsFalse();
            await Assert.That(change.On).IsEqualTo(new DateOnly(2026, 3, 14));
        }
    }

    [Test]
    public async Task Save_NewBill_IsMonthlyUnlessChanged()
    {
        // Arrange
        await OpenAsync(null, Choices());
        await ChooseAsync("What if", "A new bill");
        Field("Each payment").Input("30");

        // Act
        Button("OK").Click();
        DialogResult? result = await _dialog.Result.WaitAsync(TestTimeouts.Wait);

        // Assert
        ScenarioChange change = (ScenarioChange)result!.Data!;

        using (Assert.Multiple())
        {
            await Assert.That(change.Kind).IsEqualTo(ScenarioChangeKind.NewBill);
            await Assert.That(change.Frequency).IsEqualTo(FinanceTracker.Contracts.Bills.BillFrequency.Monthly);
            await Assert.That(change.Amount).IsEqualTo(30m);
        }
    }

    [Test]
    public async Task Save_OneOffWithoutAnAmount_StaysOpenAndSaysSo()
    {
        // Arrange
        await OpenAsync(null, Choices());
        await ChooseAsync("What if", "A one-off spend");

        // Act
        Button("OK").Click();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_dialogs.Markup).Contains("An amount must be more than 0");
            await Assert.That(_dialog.Result.IsCompleted).IsFalse();
        }
    }

    [Test]
    public async Task Kinds_OnlyThoseWithSomethingToChange()
    {
        // Arrange, no bills, goals, debts or pay
        await OpenAsync(null,
            new WhatIfChoices([], [], [], false, new DateOnly(2026, 3, 14), new DateOnly(2026, 6, 14)));

        // Act
        await OpenSelectAsync("What if");

        // Assert
        IReadOnlyList<string> offered = _popovers.WaitForElements(".mud-popover-open .mud-list-item")
            .Select(static x => x.TextContent.Trim()).ToList();

        await Assert.That(offered).IsEquivalentTo(["A new bill", "Take out a loan", "A one-off spend"]);
    }

    private static WhatIfChoices Choices() =>
        new([new WhatIfChoice(PhoneId, "Phone")], [new WhatIfChoice(HolidayId, "Holiday")], [], true,
            new DateOnly(2026, 3, 14), new DateOnly(2026, 6, 14));

    private async Task OpenAsync(ScenarioChange? change, WhatIfChoices choices)
    {
        _popovers = Render<MudPopoverProvider>();
        _dialogs = Render<MudDialogProvider>();
        IDialogService dialogService = Services.GetRequiredService<IDialogService>();
        DialogParameters<ScenarioChangeDialog> parameters = new()
        {
            { x => x.Change, change },
            { x => x.Choices, choices }
        };

        _dialog = await _dialogs.InvokeAsync(() => dialogService.ShowAsync<ScenarioChangeDialog>(null, parameters));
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
