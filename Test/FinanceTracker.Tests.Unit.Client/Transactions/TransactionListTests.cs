using Bunit;
using FinanceTracker.Client.Components.Transactions;
using FinanceTracker.Contracts.Documents;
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
            .Add(x => x.Load, LoadFrom([Transaction("Coffee", -3.5m, pending: true)])));

        // Assert
        string row = cut.WaitForElement(".ft-transaction").TextContent;

        using (Assert.Multiple())
        {
            await Assert.That(row).Contains("Coffee");
            await Assert.That(row).Contains("Current · 4 Oct 2026 · Pending");
            await Assert.That(row).Contains("Spending");
        }
    }

    [Test]
    public async Task Render_InAnotherCurrency_ShowsItsCode()
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        IRenderedComponent<TransactionList> cut = Render<TransactionList>(p => p
            .Add(x => x.Load, LoadFrom([Transaction("Cafe", -12.5m, currency: "EUR")])));

        // Assert
        string row = cut.WaitForElement(".ft-transaction").TextContent;

        using (Assert.Multiple())
        {
            await Assert.That(row).Contains("-EUR 12.50");
            await Assert.That(row).DoesNotContain("£");
        }
    }

    [Test]
    public async Task Render_AsksForTheRowsItDraws_FromTheFirst()
    {
        // Arrange
        List<(int Start, int Count)> asked = [];
        List<Transaction> transactions = [Transaction("Coffee", -3.5m), Transaction("Lunch", -8m)];

        // Act
        IRenderedComponent<TransactionList> cut = Render<TransactionList>(p => p
            .Add(x => x.Load, (start, count, cancellationToken) =>
            {
                asked.Add((start, count));
                return LoadFrom(transactions)(start, count, cancellationToken);
            }));

        // Assert
        cut.WaitForState(() => cut.FindAll(".ft-transaction").Count == 2);
        await Assert.That(asked[0].Start).IsEqualTo(0);
    }

    [Test]
    public async Task Refresh_AsksAgain()
    {
        // Arrange
        List<Transaction> transactions = [Transaction("Coffee", -3.5m)];

        IRenderedComponent<TransactionList> cut = Render<TransactionList>(p => p
            .Add(x => x.Load, LoadFrom(transactions)));

        cut.WaitForElement(".ft-transaction");
        transactions[0] = Transaction("Tea", -2m);

        // Act
        await cut.InvokeAsync(() => cut.Instance.RefreshAsync());

        // Assert
        cut.WaitForState(() => cut.Find(".ft-transaction").TextContent.Contains("Tea"));
        await Assert.That(cut.Find(".ft-transaction").TextContent).Contains("Tea");
    }

    [Test]
    public async Task Tap_RaisesTheTransaction()
    {
        // Arrange
        Transaction coffee = Transaction("Coffee", -3.5m);
        Transaction? selected = null;

        IRenderedComponent<TransactionList> cut = Render<TransactionList>(p => p
            .Add(x => x.Load, LoadFrom([coffee]))
            .Add(x => x.OnSelect, (Transaction x) => selected = x));

        // Act
        cut.WaitForElement(".ft-transaction__open").Click();

        // Assert
        await Assert.That(selected).IsSameReferenceAs(coffee);
    }

    [Test]
    public async Task Render_None_SaysSo()
    {
        // Act
        IRenderedComponent<TransactionList> cut = Render<TransactionList>(p => p.Add(x => x.Load, LoadFrom([])));

        // Assert
        cut.WaitForState(() => cut.Markup.Contains("No transactions match these filters."));
        await Assert.That(cut.FindAll(".ft-transaction")).IsEmpty();
    }

    /// <summary>
    /// Loads from <paramref name="transactions"/> as the server would, the asked for part and how many in all.
    /// </summary>
    private static Func<int, int, CancellationToken, Task<TransactionPage>> LoadFrom(
        List<Transaction> transactions) => (start, count, _) => Task.FromResult(new TransactionPage
    {
        Transactions = transactions.Skip(start).Take(count).ToList(), TotalCount = transactions.Count
    });

    internal static Transaction Transaction(string description, decimal amount, bool pending = false,
        TransactionTransfer? transfer = null, string category = "PURCHASE", TransactionBill? bill = null,
        TransactionDebt? debt = null, List<TransactionSplitPart>? splits = null, Guid? id = null,
        string? sharedBy = null, bool isReadOnly = false, TransactionAsset? asset = null, DateOnly? returnBy = null,
        DateOnly? warrantyUntil = null, int documentCount = 0, List<DocumentKind>? documentKinds = null,
        DateTime? at = null, string? belongsTo = null, string currency = "GBP") => new()
    {
        BelongsToName = belongsTo,
        DocumentKinds = documentKinds ?? Enumerable.Repeat(DocumentKind.Receipt, documentCount).ToList(),
        ReturnBy = returnBy,
        WarrantyUntil = warrantyUntil,
        TransactionId = id ?? Guid.NewGuid(),
        Description = description,
        TransactionType = amount < 0 ? "Debit" : "Credit",
        TransactionCategory = category,
        Amount = amount,
        Currency = currency,
        TransactionTime = at ?? new DateTime(2026, 10, 4, 12, 0, 0, DateTimeKind.Local),
        Pending = pending,
        Tags = [],
        AccountName = "Current",
        Transfer = transfer,
        Bill = bill,
        Debt = debt,
        Asset = asset,
        Splits = splits ?? [],
        SharedBy = sharedBy,
        IsReadOnly = isReadOnly
    };
}
