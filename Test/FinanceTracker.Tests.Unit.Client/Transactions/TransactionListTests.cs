using Bunit;
using FinanceTracker.Client.Components.Transactions;
using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Tests.Unit.Client.Transactions;

public class TransactionListTests : ComponentTestBase
{
    [Test]
    public async Task Render_ShowsWhatWhereAndHowEachCounts()
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        IRenderedComponent<TransactionList> cut = Render<TransactionList>(p => p
            .Add(x => x.Transactions, [Transaction("Coffee", -3.5m, pending: true)]));

        // Assert
        string row = cut.Find(".ft-transaction").TextContent;

        using (Assert.Multiple())
        {
            await Assert.That(row).Contains("Coffee");
            await Assert.That(row).Contains("Current · 4 Oct 2026 · Pending");
            await Assert.That(row).Contains("Spending");
        }
    }

    [Test]
    public async Task Render_MoreToLoad_OffersTheNextPage()
    {
        // Arrange, a page loaded of 55
        List<Transaction> transactions = Enumerable.Range(0, TransactionList.PageSize)
            .Select(static x => Transaction($"Transaction {x}", -1m))
            .ToList();
        int asked = 0;
        IRenderedComponent<TransactionList> cut = Render<TransactionList>(p => p
            .Add(x => x.Transactions, transactions)
            .Add(x => x.TotalCount, TransactionList.PageSize + 5)
            .Add(x => x.OnShowMore, () => asked++));

        // Act
        cut.Find(".ft-transaction-list__more button").Click();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.FindAll(".ft-transaction")).Count().IsEqualTo(TransactionList.PageSize);
            await Assert.That(cut.Find(".ft-transaction-list__more").TextContent.Trim()).IsEqualTo("Show 5 more");
            await Assert.That(asked).IsEqualTo(1);
        }
    }

    [Test]
    public async Task Render_AllLoaded_OffersNoMore()
    {
        // Act
        IRenderedComponent<TransactionList> cut = Render<TransactionList>(p => p
            .Add(x => x.Transactions, [Transaction("Coffee", -3.5m)])
            .Add(x => x.TotalCount, 1));

        // Assert
        await Assert.That(cut.FindAll(".ft-transaction-list__more")).IsEmpty();
    }

    [Test]
    public async Task Tap_RaisesTheTransaction()
    {
        // Arrange
        Transaction coffee = Transaction("Coffee", -3.5m);
        Transaction? selected = null;
        IRenderedComponent<TransactionList> cut = Render<TransactionList>(p => p
            .Add(x => x.Transactions, [coffee])
            .Add(x => x.OnSelect, (Transaction x) => selected = x));

        // Act
        cut.Find(".ft-transaction__open").Click();

        // Assert
        await Assert.That(selected).IsSameReferenceAs(coffee);
    }

    [Test]
    public async Task Render_None_SaysSo()
    {
        // Act
        IRenderedComponent<TransactionList> cut = Render<TransactionList>(p => p.Add(x => x.Transactions, []));

        // Assert
        await Assert.That(cut.Markup).Contains("No transactions match these filters.");
    }

    internal static Transaction Transaction(string description, decimal amount, bool pending = false,
        TransactionTransfer? transfer = null, string category = "PURCHASE", TransactionBill? bill = null,
        TransactionDebt? debt = null, List<TransactionSplitPart>? splits = null, Guid? id = null,
        string? sharedBy = null, bool isReadOnly = false) => new()
    {
        TransactionId = id ?? Guid.NewGuid(),
        Description = description,
        TransactionType = amount < 0 ? "Debit" : "Credit",
        TransactionCategory = category,
        Amount = amount,
        Currency = "GBP",
        TransactionTime = new DateTime(2026, 10, 4, 12, 0, 0, DateTimeKind.Local),
        Pending = pending,
        Tags = [],
        AccountName = "Current",
        Transfer = transfer,
        Bill = bill,
        Debt = debt,
        Splits = splits ?? [],
        SharedBy = sharedBy,
        IsReadOnly = isReadOnly
    };
}
