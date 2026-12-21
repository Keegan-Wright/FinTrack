using FinanceTracker.Client.Components.Transactions;
using FinanceTracker.Contracts.Transactions;
using TUnit.Assertions.Enums;

namespace FinanceTracker.Tests.Unit.Client.Transactions;

public class TransactionPagesTests
{
    private const int PageSize = TransactionPages.PageSize;

    private static readonly List<Transaction> All = Enumerable.Range(0, PageSize * 2 + 10)
        .Select(static x => TransactionListTests.Transaction($"Shop {x}", -1m))
        .ToList();

    private readonly TransactionPages _pages = new();
    private readonly List<int> _fetched = [];

    [Test]
    public async Task Range_OnOnePage_FetchesOnlyThatPage()
    {
        // Act
        TransactionPage range = await RangeAsync(PageSize + 5, 10);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(Descriptions(range))
                .IsEquivalentTo(Shops(PageSize + 5, 10), CollectionOrdering.Matching);

            await Assert.That(range.TotalCount).IsEqualTo(All.Count);
            await Assert.That(_fetched).IsEquivalentTo([1], CollectionOrdering.Matching);
        }
    }

    [Test]
    public async Task Range_OverTwoPages_FetchesBothInOrder()
    {
        // Act
        TransactionPage range = await RangeAsync(PageSize - 5, 10);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(Descriptions(range))
                .IsEquivalentTo(Shops(PageSize - 5, 10), CollectionOrdering.Matching);

            await Assert.That(_fetched).IsEquivalentTo([0, 1], CollectionOrdering.Matching);
        }
    }

    [Test]
    public async Task Range_AlreadyFetched_IsNotFetchedAgain()
    {
        // Arrange
        await RangeAsync(0, 20);

        // Act
        TransactionPage range = await RangeAsync(10, 20);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(Descriptions(range))
                .IsEquivalentTo(Shops(10, 20), CollectionOrdering.Matching);

            await Assert.That(_fetched).IsEquivalentTo([0], CollectionOrdering.Matching);
        }
    }

    [Test]
    public async Task Range_PastTheEnd_GivesWhatThereIs()
    {
        // Arrange, the first page tells how many there are
        await RangeAsync(0, 1);

        // Act
        TransactionPage range = await RangeAsync(All.Count - 5, PageSize);

        // Assert, nothing asked for beyond the last page
        using (Assert.Multiple())
        {
            await Assert.That(Descriptions(range))
                .IsEquivalentTo(Shops(All.Count - 5, 5), CollectionOrdering.Matching);

            await Assert.That(_fetched).IsEquivalentTo([0, 2], CollectionOrdering.Matching);
        }
    }

    [Test]
    public async Task Range_SortedDifferently_FetchesAgain()
    {
        // Arrange
        await RangeAsync(0, 10);

        // Act
        await RangeAsync(0, 10, [new TransactionSort { Column = TransactionSortColumn.Amount }]);
        await RangeAsync(0, 10, [new TransactionSort { Column = TransactionSortColumn.Amount }]);

        // Assert, once for each sorting
        await Assert.That(_fetched).IsEquivalentTo([0, 0], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Clear_FetchesAgain()
    {
        // Arrange
        await RangeAsync(0, 10);

        // Act
        _pages.Clear();
        await RangeAsync(0, 10);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_fetched).IsEquivalentTo([0, 0], CollectionOrdering.Matching);
            await Assert.That(_pages.IsEmpty).IsFalse();
        }
    }

    [Test]
    public async Task Clear_WhileFetching_DoesNotKeepWhatCameBack()
    {
        // Arrange, the fetch finishes after the clear, e.g. new filters while it was on its way
        TaskCompletionSource<TransactionPage> slow = new();

        Task<TransactionPage> fetching =
            _pages.RangeAsync(0, 10, [], (_, _) => slow.Task, CancellationToken.None);

        // Act
        _pages.Clear();
        slow.SetResult(Page(0));
        await fetching;

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_pages.IsEmpty).IsTrue();
            await Assert.That(_pages.TotalCount).IsNull();
        }
    }

    [Test]
    public async Task Replace_Fetched_SwapsItIn()
    {
        // Arrange
        await RangeAsync(0, 10);
        Transaction tagged = TransactionListTests.Transaction("Tagged", -1m, id: All[3].TransactionId);

        // Act
        bool replaced = _pages.Replace(tagged);

        // Assert
        TransactionPage range = await RangeAsync(0, 10);

        using (Assert.Multiple())
        {
            await Assert.That(replaced).IsTrue();
            await Assert.That(range.Transactions[3].Description).IsEqualTo("Tagged");
            await Assert.That(_fetched).IsEquivalentTo([0], CollectionOrdering.Matching);
        }
    }

    [Test]
    public async Task Replace_NotFetched_IsLeft()
    {
        // Act
        bool replaced = _pages.Replace(All[3]);

        // Assert
        await Assert.That(replaced).IsFalse();
    }

    private Task<TransactionPage> RangeAsync(int start, int count, List<TransactionSort>? sorts = null) =>
        _pages.RangeAsync(start, count, sorts ?? [], (page, _) =>
        {
            _fetched.Add(page);
            return Task.FromResult(Page(page));
        }, CancellationToken.None);

    private static TransactionPage Page(int page) => new()
    {
        Transactions = All.Skip(page * PageSize).Take(PageSize).ToList(), TotalCount = All.Count
    };

    private static List<string> Descriptions(TransactionPage range) =>
        range.Transactions.Select(static x => x.Description).ToList();

    private static List<string> Shops(int start, int count) =>
        Enumerable.Range(start, count).Select(static x => $"Shop {x}").ToList();
}
