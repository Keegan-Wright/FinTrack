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
            await Assert.That(source.AccountId).IsEqualTo(YourPaydayAllocationsTests.SaverId);
            await Assert.That(source.Basis).IsEqualTo(AllocationBasis.MovedIn);
            await Assert.That(source.FromAccountId).IsEqualTo(YourPaydayAllocationsTests.AccountId);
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

    [Test]
    public async Task Save_HouseholdsPay_ReturnsWhoPaysInAndWhatTheyKeep()
    {
        // Arrange, everyone whose pay is known starts chosen
        await OpenAsync();
        await ChooseAsync("The account it arrives in", "Holiday saver");
        await ChooseAsync("What's shared out", "My household's pay");
        Input("Alex keeps").Input("550");

        // Act
        Button("OK").Click();
        DialogResult? result = await _dialog.Result.WaitAsync(TestTimeouts.Wait);

        // Assert
        SavePaydayAllocation source = (SavePaydayAllocation)result!.Data!;

        using (Assert.Multiple())
        {
            await Assert.That(source.Sharing).IsEqualTo(PotSharing.KeepSome);

            await Assert.That(source.Payers.Select(static x => (x.MemberId, x.AccountId, x.Kept))).IsEquivalentTo(
            [
                (YourPaydayAllocationsTests.AlexId, (Guid?)YourPaydayAllocationsTests.AccountId, 550m),
                (YourPaydayAllocationsTests.SamId, null, 0m)
            ]);

            await Assert.That(source.IsShownToPayers).IsFalse();
        }
    }

    [Test]
    public async Task Save_HouseholdsPayMovingTheRestOn_ReturnsWhereTo()
    {
        // Arrange
        await OpenAsync();
        await ChooseAsync("The account it arrives in", "Holiday saver");
        await ChooseAsync("What's shared out", "My household's pay");
        await ChooseAsync("Move the rest on to", "Current account");

        // Act
        Button("OK").Click();
        DialogResult? result = await _dialog.Result.WaitAsync(TestTimeouts.Wait);

        // Assert
        SavePaydayAllocation source = (SavePaydayAllocation)result!.Data!;
        await Assert.That(source.RestAccountId).IsEqualTo(YourPaydayAllocationsTests.AccountId);
    }

    [Test]
    public async Task Save_HouseholdsPayWithNobodyChosen_StaysOpenAndSaysSo()
    {
        // Arrange
        await OpenAsync();
        await ChooseAsync("The account it arrives in", "Holiday saver");
        await ChooseAsync("What's shared out", "My household's pay");
        Input("Alex (you)").Change(false);
        Input("Sam").Change(false);

        // Act
        Button("OK").Click();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_dialogs.Markup).Contains("Choose who pays in");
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
            { x => x.Accounts, YourPaydayAllocationsTests.Choices().Accounts },
            { x => x.People, YourPaydayAllocationsTests.Choices().People }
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

    /// <summary>
    /// The text box or tick box labelled <paramref name="label"/>.
    /// </summary>
    private IElement Input(string label) =>
        _dialogs.FindAll("label")
            .Where(x => x.TextContent.Trim() == label)
            .Select(static x => x.QuerySelector("input") ?? x.ParentElement!.QuerySelector("input"))
            .First(static x => x is not null)!;

    private IElement Button(string text) =>
        _dialogs.FindAll("button").Single(x => x.TextContent.Trim() == text);
}
