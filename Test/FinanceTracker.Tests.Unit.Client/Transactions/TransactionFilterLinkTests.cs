using FinanceTracker.Client.Components.Transactions;
using FinanceTracker.Contracts.Transactions;
using TUnit.Assertions.Enums;

namespace FinanceTracker.Tests.Unit.Client.Transactions;

public class TransactionFilterLinkTests
{
    [Test]
    public async Task Write_IsReadBackTheSame()
    {
        // Arrange, with everything that means something in an address
        Guid account = Guid.NewGuid();
        TransactionFilterLink link = new()
        {
            From = new DateOnly(2026, 5, 1),
            To = new DateOnly(2026, 5, 31),
            AccountIds = [account],
            Tags = ["Food & Dining", "50% off = #1?"],
            Text = "Luigi's + co"
        };

        // Act
        TransactionFilterLink read = TransactionFilterLink.Read($"https://fintrack.example.test/Reports{link.Write()}");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(read.From).IsEqualTo(link.From);
            await Assert.That(read.To).IsEqualTo(link.To);
            await Assert.That(read.AccountIds).IsEquivalentTo([account]);
            await Assert.That(read.Tags).IsEquivalentTo(link.Tags, CollectionOrdering.Matching);
            await Assert.That(read.Text).IsEqualTo(link.Text);
        }
    }

    [Test]
    public async Task IsEmpty_NoFilters_IsTrue() =>
        await Assert.That(TransactionFilterLink.Read("https://fintrack.example.test/Transactions").IsEmpty).IsTrue();

    [Test]
    [Arguments("https://fintrack.example.test/Transactions#from=2026-05-01")]
    [Arguments("https://fintrack.example.test/Transactions#tag=Groceries")]
    [Arguments("https://fintrack.example.test/Transactions#text=Super")]
    public async Task IsEmpty_AnyFilter_IsFalse(string address) =>
        await Assert.That(TransactionFilterLink.Read(address).IsEmpty).IsFalse();

    [Test]
    public async Task Write_NoFilters_IsEmpty() =>
        await Assert.That(new TransactionFilterLink().Write()).IsEmpty();

    [Test]
    [Arguments("https://fintrack.example.test/Reports")]
    [Arguments("https://fintrack.example.test/Reports#")]
    [Arguments("https://fintrack.example.test/Reports#from=yesterday&to=&account=mine&other=1&tag")]
    public async Task Read_NothingItKnows_IsNoFilters(string address) =>
        await Assert.That(TransactionFilterLink.Read(address).Write()).IsEmpty();

    [Test]
    public async Task From_IsTheFiltersThePageApplies()
    {
        // Act
        FilterTransactions request = ActiveTransactionFilters
            .From(TransactionFilterLink.Read("/Transactions#from=2026-05-01&tag=Groceries&text=shop"))
            .ToRequest(TimeZoneInfo.Utc);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(request.FromDate).IsEqualTo(new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc));
            await Assert.That(request.ToDate).IsNull();
            await Assert.That(request.Tags!).IsEquivalentTo(["Groceries"]);
            await Assert.That(request.SearchTerm).IsEqualTo("shop");
        }
    }
}
