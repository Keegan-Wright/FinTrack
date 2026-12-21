using AngleSharp.Dom;
using Bunit;
using FinanceTracker.Client.Components.Transactions;
using FinanceTracker.Contracts.Transactions;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace FinanceTracker.Tests.Unit.Client.Transactions;

public class PurchaseDatesDialogTests : ComponentTestBase
{
    private IRenderedComponent<MudDialogProvider> _dialogs = null!;
    private IDialogReference _dialog = null!;

    [Test]
    public async Task Opened_SaysWhereAndWhenItWasBought_AndWhenTheRemindersCome()
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        await OpenAsync(TransactionListTests.Transaction("ELECTRICALS", -49.99m));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_dialogs.Markup).Contains("Add return or warranty");
            await Assert.That(_dialogs.Markup).Contains("Bought at ELECTRICALS on 4 October 2026");
            await Assert.That(_dialogs.Markup).Contains("notified 3 days before");
            await Assert.That(_dialogs.Markup).Contains("notified a month before");
        }
    }

    [Test]
    public async Task Save_AsItOpens_KeepsTheDatesItHas()
    {
        // Arrange
        using CultureScope culture = new();

        await OpenAsync(TransactionListTests.Transaction("ELECTRICALS", -49.99m,
            returnBy: new DateOnly(2026, 11, 3), warrantyUntil: new DateOnly(2028, 10, 4)));

        bool titledEdit = _dialogs.Markup.Contains("Edit return or warranty", StringComparison.Ordinal);

        // Act
        Button("OK").Click();
        DialogResult? result = await _dialog.Result.WaitAsync(TestTimeouts.Wait);

        // Assert
        ChangePurchaseDates saved = (ChangePurchaseDates)result!.Data!;

        using (Assert.Multiple())
        {
            await Assert.That(titledEdit).IsTrue();
            await Assert.That(saved.ReturnBy).IsEqualTo(new DateOnly(2026, 11, 3));
            await Assert.That(saved.WarrantyUntil).IsEqualTo(new DateOnly(2028, 10, 4));
        }
    }

    [Test]
    public async Task Save_NothingPicked_ClearsThem()
    {
        // Arrange
        using CultureScope culture = new();
        await OpenAsync(TransactionListTests.Transaction("ELECTRICALS", -49.99m));

        // Act
        Button("OK").Click();
        DialogResult? result = await _dialog.Result.WaitAsync(TestTimeouts.Wait);

        // Assert
        ChangePurchaseDates saved = (ChangePurchaseDates)result!.Data!;

        using (Assert.Multiple())
        {
            await Assert.That(saved.ReturnBy).IsNull();
            await Assert.That(saved.WarrantyUntil).IsNull();
        }
    }

    private async Task OpenAsync(Transaction transaction)
    {
        Render<MudPopoverProvider>();
        _dialogs = Render<MudDialogProvider>();
        IDialogService dialogService = Services.GetRequiredService<IDialogService>();
        DialogParameters<PurchaseDatesDialog> parameters = new() { { x => x.Transaction, transaction } };
        _dialog = await _dialogs.InvokeAsync(() => dialogService.ShowAsync<PurchaseDatesDialog>(null, parameters));
    }

    private IElement Button(string text) =>
        _dialogs.FindAll("button").Single(x => x.TextContent.Trim() == text);
}
