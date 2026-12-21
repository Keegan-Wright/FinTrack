using AngleSharp.Dom;
using Bunit;
using FinanceTracker.Client.Components.MoneyOwed;
using FinanceTracker.Contracts.MoneyOwed;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace FinanceTracker.Tests.Unit.Client.MoneyOwed;

public class MoneyBackDialogTests : ComponentTestBase
{
    private readonly MoneyInChoice _sam = Choice("SAM SMITH", 30m);
    private readonly MoneyInChoice _refund = Choice("CONCERT TICKETS REFUND", 60m);
    private IRenderedComponent<MudDialogProvider> _dialogs = null!;
    private IRenderedComponent<MudPopoverProvider> _popovers = null!;
    private IDialogReference _dialog = null!;

    [Test]
    public async Task Open_StartsOnTheLikeliest()
    {
        // Arrange
        using CultureScope culture = new();
        await OpenAsync([_sam, _refund]);

        // Act
        Button("OK").Click();
        DialogResult? result = await _dialog.Result.WaitAsync(TestTimeouts.Wait);

        // Assert
        await Assert.That(((TickOffMoneyBack)result!.Data!).TransactionId).IsEqualTo(_sam.TransactionId);
    }

    [Test]
    public async Task Choose_AnotherWay_ReturnsNoMoneyIn()
    {
        // Arrange
        using CultureScope culture = new();
        await OpenAsync([_sam, _refund]);
        await ChooseAsync("Another way, e.g. cash");

        // Act
        Button("OK").Click();
        DialogResult? result = await _dialog.Result.WaitAsync(TestTimeouts.Wait);

        // Assert
        await Assert.That(((TickOffMoneyBack)result!.Data!).TransactionId).IsNull();
    }

    [Test]
    public async Task Choose_OtherMoneyIn_ReturnsIt()
    {
        // Arrange
        using CultureScope culture = new();
        await OpenAsync([_sam, _refund]);
        await ChooseAsync(MoneyOwedText.Choice(_refund));

        // Act
        Button("OK").Click();
        DialogResult? result = await _dialog.Result.WaitAsync(TestTimeouts.Wait);

        // Assert
        await Assert.That(((TickOffMoneyBack)result!.Data!).TransactionId).IsEqualTo(_refund.TransactionId);
    }

    [Test]
    public async Task Open_NoMoneyIn_StartsOnAnotherWayAndSaysWhy()
    {
        // Arrange
        using CultureScope culture = new();
        await OpenAsync([]);
        string helperText = _dialogs.Find(".mud-input-helper-text").TextContent;

        // Act
        Button("OK").Click();
        DialogResult? result = await _dialog.Result.WaitAsync(TestTimeouts.Wait);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(((TickOffMoneyBack)result!.Data!).TransactionId).IsNull();
            await Assert.That(helperText).Contains("No money in since the payment");
        }
    }

    [Test]
    public async Task Open_AlreadyBack_StartsOnTheMoneyInItCameAs()
    {
        // Arrange
        using CultureScope culture = new();

        OwedMoney back = MoneyOwedTextTests.Owed(backOn: new DateOnly(2026, 12, 3),
            backTransactionId: _refund.TransactionId, backDescription: _refund.Description);

        await OpenAsync([_sam, _refund], back);

        // Act
        Button("OK").Click();
        DialogResult? result = await _dialog.Result.WaitAsync(TestTimeouts.Wait);

        // Assert
        await Assert.That(((TickOffMoneyBack)result!.Data!).TransactionId).IsEqualTo(_refund.TransactionId);
    }

    internal static MoneyInChoice Choice(string description, decimal amount) => new()
    {
        TransactionId = Guid.NewGuid(),
        Description = description,
        Amount = amount,
        On = new DateOnly(2026, 12, 3)
    };

    private async Task OpenAsync(List<MoneyInChoice> choices, OwedMoney? owed = null)
    {
        _popovers = Render<MudPopoverProvider>();
        _dialogs = Render<MudDialogProvider>();
        IDialogService dialogService = Services.GetRequiredService<IDialogService>();
        DialogParameters<MoneyBackDialog> parameters = new()
        {
            { x => x.Owed, owed ?? MoneyOwedTextTests.Owed(from: "Sam") },
            { x => x.Choices, choices }
        };

        _dialog = await _dialogs.InvokeAsync(() => dialogService.ShowAsync<MoneyBackDialog>(null, parameters));
    }

    /// <summary>
    /// Opens the select and clicks <paramref name="text"/>, as a user would.
    /// </summary>
    private async Task ChooseAsync(string text)
    {
        IElement select = _dialogs.FindAll(".mud-input-control")
            .Single(x => x.QuerySelector("label")?.TextContent.Trim() == "Came back as");

        await select.MouseDownAsync(new MouseEventArgs());

        IElement option = _popovers.WaitForElements(".mud-popover-open .mud-list-item")
            .Single(x => x.TextContent.Trim() == text);

        await option.ClickAsync(new MouseEventArgs());
    }

    private IElement Button(string text) =>
        _dialogs.FindAll("button").Single(x => x.TextContent.Trim() == text);
}
