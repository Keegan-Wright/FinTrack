using Bunit;
using FinanceTracker.Client.Components.Transactions;
using FinanceTracker.Contracts.Classifications;
using FinanceTracker.Contracts.HouseholdMember;
using FinanceTracker.Contracts.Transactions;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace FinanceTracker.Tests.Unit.Client.Transactions;

public class SplitTransactionDialogTests : ComponentTestBase
{
    private IRenderedComponent<MudDialogProvider> _provider = null!;

    [Test]
    public async Task Open_StartsWithTwoEmptyPartsAndTheWholeAmountLeft()
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        await OpenAsync(TransactionListTests.Transaction("Supermarket", -100m));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_provider.FindAll(".ft-split__part")).Count().IsEqualTo(2);
            await Assert.That(Remaining()).IsEqualTo("£100.00 left to split");
            await Assert.That(Button("Save").HasAttribute("disabled")).IsTrue();
            await Assert.That(Button("Remove part 1").HasAttribute("disabled")).IsTrue();
        }
    }

    [Test]
    public async Task PutTheRest_FillsThePartSoItAddsUp_AndSaveReturnsTheParts()
    {
        // Arrange
        using CultureScope culture = new();
        IDialogReference dialog = await OpenAsync(TransactionListTests.Transaction("Supermarket", -100m));
        AmountInputs()[0].Input("60");
        _provider.WaitForState(() => Remaining() == "£40.00 left to split");

        // Act
        Button("Put the rest in part 2").Click();
        _provider.WaitForState(() => Remaining() == "The parts add up");
        Button("Save").Click();
        DialogResult? result = await dialog.Result.WaitAsync(TestTimeouts.Wait);

        // Assert
        SplitTransaction request = (SplitTransaction)result!.Data!;
        await Assert.That(request.Parts.Select(static x => x.Amount)).IsEquivalentTo([-60m, -40m]);
    }

    [Test]
    public async Task TooMuch_SaysBySoAndCantSave()
    {
        // Arrange
        using CultureScope culture = new();
        await OpenAsync(TransactionListTests.Transaction("Supermarket", -100m));

        // Act
        AmountInputs()[0].Input("70");
        _provider.WaitForState(() => Remaining() == "£30.00 left to split");
        AmountInputs()[1].Input("40");

        // Assert
        _provider.WaitForState(() => Remaining() == "£10.00 more than the transaction");
        await Assert.That(Button("Save").HasAttribute("disabled")).IsTrue();
    }

    [Test]
    public async Task AddAPart_AddsOne_AndPartsCanThenBeRemoved()
    {
        // Arrange
        await OpenAsync(TransactionListTests.Transaction("Supermarket", -100m));

        // Act
        Button("Add a part").Click();
        _provider.WaitForState(() => _provider.FindAll(".ft-split__part").Count == 3);
        Button("Remove part 3").Click();

        // Assert
        _provider.WaitForState(() => _provider.FindAll(".ft-split__part").Count == 2);
        await Assert.That(_provider.FindAll(".ft-split__part")).Count().IsEqualTo(2);
    }

    [Test]
    public async Task Open_AlreadySplit_StartsFromItsPartsAndSavesTheirTags()
    {
        // Arrange
        Guid groceries = Guid.NewGuid();

        Transaction transaction = TransactionListTests.Transaction("Supermarket", -100m, splits:
        [
            new TransactionSplitPart { Amount = -60m, TagId = groceries, Tag = "Groceries" },
            new TransactionSplitPart { Amount = -40m }
        ]);

        IDialogReference dialog = await OpenAsync(transaction,
            [new Classification { ClassificationId = groceries, Tag = "Groceries" }]);

        // Act
        Button("Save").Click();
        DialogResult? result = await dialog.Result.WaitAsync(TestTimeouts.Wait);

        // Assert
        SplitTransaction request = (SplitTransaction)result!.Data!;

        await Assert.That(request.Parts.Select(static x => (x.Amount, x.TagId)))
            .IsEquivalentTo([(-60m, (Guid?)groceries), (-40m, null)]);
    }

    [Test]
    public async Task HalveWith_SplitsItInTwo_TheOtherHalfTheirs()
    {
        // Arrange
        using CultureScope culture = new();
        HouseholdMember sam = new() { Id = Guid.NewGuid(), FirstName = "Sam", LastName = "Smith" };

        IDialogReference dialog = await OpenAsync(TransactionListTests.Transaction("Supermarket", -25.01m),
            members: [sam]);

        // Act
        Button("Halve with Sam").Click();
        _provider.WaitForState(() => Remaining() == "The parts add up");
        Button("Save").Click();
        DialogResult? result = await dialog.Result.WaitAsync(TestTimeouts.Wait);

        // Assert
        SplitTransaction request = (SplitTransaction)result!.Data!;

        await Assert.That(request.Parts.Select(static x => (x.Amount, x.HouseholdMemberId))).IsEquivalentTo(
        [
            (-12.51m, (Guid?)null),
            (-12.50m, sam.Id)
        ]);
    }

    [Test]
    public async Task Open_MoneyIn_HasNoOneToShareWith()
    {
        // Arrange
        HouseholdMember sam = new() { Id = Guid.NewGuid(), FirstName = "Sam", LastName = "Smith" };

        // Act
        await OpenAsync(TransactionListTests.Transaction("Refund", 100m), members: [sam]);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_provider.FindAll(".ft-split__halves")).IsEmpty();
            await Assert.That(_provider.FindAll(".ft-split__whose")).IsEmpty();
        }
    }

    private async Task<IDialogReference> OpenAsync(Transaction transaction, List<Classification>? tags = null,
        List<HouseholdMember>? members = null)
    {
        _provider = Render<MudDialogProvider>();
        IDialogService dialogService = Services.GetRequiredService<IDialogService>();
        DialogParameters<SplitTransactionDialog> parameters = new()
        {
            { x => x.Transaction, transaction },
            { x => x.Tags, tags ?? [] },
            { x => x.Members, members ?? [] }
        };

        return await _provider.InvokeAsync(() => dialogService.ShowAsync<SplitTransactionDialog>(null, parameters));
    }

    private IReadOnlyList<AngleSharp.Dom.IElement> AmountInputs() =>
        _provider.FindAll(".ft-split__amount input");

    private string Remaining() => _provider.Find(".ft-split__remaining").TextContent.Trim();

    private AngleSharp.Dom.IElement Button(string name) =>
        _provider.FindAll("button").Single(x =>
            x.TextContent.Trim() == name || x.GetAttribute("aria-label") == name);
}
