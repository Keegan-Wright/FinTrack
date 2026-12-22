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

public class AllocationSourceDialogTests : ComponentTestBase
{
    private IRenderedComponent<MudDialogProvider> _dialogs = null!;
    private IRenderedComponent<MudPopoverProvider> _popovers = null!;
    private IDialogReference _dialog = null!;

    public AllocationSourceDialogTests() =>
        Services.AddScoped<IValidator<SavePaydayAllocation>, SavePaydayAllocationValidator>();

    [Test]
    public async Task Save_MovedIn_ReturnsTheAccountItComesFrom()
    {
        // Arrange
        await OpenAsync();
        await ChooseAsync("The account it arrives in", "Holiday saver");
        await ChooseAsync("What's shared out", "Money moved in from another account");
        await ChooseAsync("The account it's moved in from", "Current account");

        // Act
        Button("OK").Click();
        DialogResult? result = await _dialog.Result.WaitAsync(TestTimeouts.Wait);

        // Assert
        SavePaydayAllocation source = (SavePaydayAllocation)result!.Data!;

        using (Assert.Multiple())
        {
            await Assert.That(source.AccountId).IsEqualTo(YourPaydayAllocations.SaverId);
            await Assert.That(source.Basis).IsEqualTo(AllocationBasis.MovedIn);
            await Assert.That(source.FromAccountId).IsEqualTo(YourPaydayAllocations.AccountId);
        }
    }

    [Test]
    public async Task MovedIn_DoesNotOfferTheAccountItArrivesIn()
    {
        // Arrange
        await OpenAsync();
        await ChooseAsync("The account it arrives in", "Holiday saver");
        await ChooseAsync("What's shared out", "Money moved in from another account");

        // Act
        await OpenSelectAsync("The account it's moved in from");

        // Assert
        IReadOnlyList<string> offered = _popovers.WaitForElements(".mud-popover-open .mud-list-item")
            .Select(static x => x.TextContent.Trim()).ToList();

        await Assert.That(offered).IsEquivalentTo(["Current account"]);
    }

    [Test]
    public async Task Save_MovedInWithoutWhereFrom_StaysOpenAndSaysSo()
    {
        // Arrange
        await OpenAsync();
        await ChooseAsync("The account it arrives in", "Holiday saver");
        await ChooseAsync("What's shared out", "Money moved in from another account");

        // Act
        Button("OK").Click();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_dialogs.Markup).Contains("Choose another account the money is moved in from");
            await Assert.That(_dialog.Result.IsCompleted).IsFalse();
        }
    }

    private async Task OpenAsync()
    {
        _popovers = Render<MudPopoverProvider>();
        _dialogs = Render<MudDialogProvider>();
        IDialogService dialogService = Services.GetRequiredService<IDialogService>();
        DialogParameters<AllocationSourceDialog> parameters = new()
        {
            { x => x.Source, null },
            { x => x.Accounts, YourPaydayAllocations.Choices().Accounts }
        };

        _dialog = await _dialogs.InvokeAsync(() => dialogService.ShowAsync<AllocationSourceDialog>(null, parameters));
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

    private IElement Button(string text) =>
        _dialogs.FindAll("button").Single(x => x.TextContent.Trim() == text);
}
