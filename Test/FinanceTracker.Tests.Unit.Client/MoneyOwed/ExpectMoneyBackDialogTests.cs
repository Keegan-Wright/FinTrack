using AngleSharp.Dom;
using Bunit;
using FinanceTracker.Client.Components.MoneyOwed;
using FinanceTracker.Contracts.MoneyOwed;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Contracts.Validation;
using FinanceTracker.Tests.Unit.Client.Transactions;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace FinanceTracker.Tests.Unit.Client.MoneyOwed;

public class ExpectMoneyBackDialogTests : ComponentTestBase
{
    private IRenderedComponent<MudDialogProvider> _dialogs = null!;
    private IDialogReference _dialog = null!;

    public ExpectMoneyBackDialogTests() =>
        Services.AddScoped<IValidator<ExpectMoneyBack>, ExpectMoneyBackValidator>();

    [Test]
    public async Task Save_AsItOpens_ExpectsAllOfItBackInTwoWeeks()
    {
        // Arrange
        using CultureScope culture = new();
        Transaction tickets = TransactionListTests.Transaction("CONCERT TICKETS", -60m);
        await OpenAsync(tickets);

        // Act
        Button("OK").Click();
        DialogResult? result = await _dialog.Result.WaitAsync(TestTimeouts.Wait);

        // Assert
        ExpectMoneyBack saved = (ExpectMoneyBack)result!.Data!;

        using (Assert.Multiple())
        {
            await Assert.That(saved.TransactionId).IsEqualTo(tickets.TransactionId);
            await Assert.That(saved.Amount).IsEqualTo(60m);
            await Assert.That(saved.From).IsNull();

            await Assert.That(saved.DueOn)
                .IsEqualTo(DateOnly.FromDateTime(tickets.TransactionTime.ToLocalTime().Date.AddDays(14)));
        }
    }

    [Test]
    public async Task Save_AShareFromSomeone_ReturnsThem()
    {
        // Arrange
        using CultureScope culture = new();
        await OpenAsync(TransactionListTests.Transaction("CONCERT TICKETS", -60m));
        Field("Amount").Input("30");
        Field("Who from").Input("Sam");

        // Act
        Button("OK").Click();
        DialogResult? result = await _dialog.Result.WaitAsync(TestTimeouts.Wait);

        // Assert
        ExpectMoneyBack saved = (ExpectMoneyBack)result!.Data!;

        using (Assert.Multiple())
        {
            await Assert.That(saved.Amount).IsEqualTo(30m);
            await Assert.That(saved.From).IsEqualTo("Sam");
        }
    }

    [Test]
    public async Task Save_Nothing_StaysOpenAndSaysSo()
    {
        // Arrange
        using CultureScope culture = new();
        await OpenAsync(TransactionListTests.Transaction("CONCERT TICKETS", -60m));
        Field("Amount").Input("0");

        // Act
        Button("OK").Click();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_dialogs.Markup).Contains("Enter more than nothing");
            await Assert.That(_dialog.Result.IsCompleted).IsFalse();
        }
    }

    private async Task OpenAsync(Transaction transaction)
    {
        Render<MudPopoverProvider>();
        _dialogs = Render<MudDialogProvider>();
        IDialogService dialogService = Services.GetRequiredService<IDialogService>();
        DialogParameters<ExpectMoneyBackDialog> parameters = new() { { x => x.Transaction, transaction } };
        _dialog = await _dialogs.InvokeAsync(() => dialogService.ShowAsync<ExpectMoneyBackDialog>(null, parameters));
    }

    private IElement Field(string label) =>
        _dialogs.FindAll(".mud-input-control")
            .Single(x => x.QuerySelector("label")?.TextContent.Trim() == label)
            .QuerySelector("input")!;

    private IElement Button(string text) =>
        _dialogs.FindAll("button").Single(x => x.TextContent.Trim() == text);
}
