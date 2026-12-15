using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Client.Components.BulkChanges;
using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Tests.Unit.Client.BulkChanges;

public class BulkChangeTextTests
{
    [Test]
    public async Task Done_AllChanged_SaysHowMany() =>
        await Assert.That(BulkChangeText.Done(BulkChange.AddTags, new ChangedTransactions { Changed = 48 }))
            .IsEqualTo("Tagged 48 transactions");

    [Test]
    public async Task Done_SomeLeft_SaysSo() =>
        await Assert.That(BulkChangeText.Done(BulkChange.ExpectMoneyBack,
                new ChangedTransactions { Changed = 1, Skipped = 2 }))
            .IsEqualTo("Expecting money back for 1 transaction. 2 were left as they were.");

    [Test]
    public async Task Done_OneLeft_IsSingular() =>
        await Assert.That(BulkChangeText.Done(BulkChange.MarkAsTransfer,
                new ChangedTransactions { Changed = 3, Skipped = 1 }))
            .IsEqualTo("Marked 3 transactions as transfers. 1 was left as it was.");

    [Test]
    public async Task Title_SaysWhatAndHowMany()
    {
        // Arrange
        using CultureScope culture = new();

        // Act and assert
        await Assert.That(BulkChangeText.Title(BulkChange.PayBill, 1_250))
            .IsEqualTo("Link 1,250 transactions to a bill");
    }

    [Test]
    public async Task All_HasALabelForEach() =>
        await Assert.That(BulkChangeText.All.Select(BulkChangeText.Label)).IsEquivalentTo([
            "Add tags", "Remove tags", "It's a transfer", "Not a transfer", "Pays a bill", "Pays off a debt",
            "Into or out of an asset", "Expecting money back", "Who they belong to"
        ]);
}
