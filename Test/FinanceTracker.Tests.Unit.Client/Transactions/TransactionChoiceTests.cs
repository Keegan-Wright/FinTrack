using FinanceTracker.Client.Components.Transactions;
using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Tests.Unit.Client.Transactions;

public class TransactionChoiceTests
{
    private static readonly Transaction Supermarket = TransactionListTests.Transaction("Supermarket", -100m);

    private static readonly Transaction Cafe = TransactionListTests.Transaction("Cafe", -5m);

    private static readonly ChangeTransactions AddTags = new()
    {
        Change = BulkChange.AddTags, TagIds = [Guid.NewGuid()]
    };

    [Test]
    public async Task Toggle_TwiceOnOne_TicksThenUnticksIt()
    {
        TransactionChoice choice = new();
        choice.Start();

        choice.Toggle(Supermarket);
        bool ticked = choice.IsChosen(Supermarket);
        choice.Toggle(Supermarket);

        await Assert.That(ticked).IsTrue();
        await Assert.That(choice.IsChosen(Supermarket)).IsFalse();
    }

    [Test]
    public async Task Toggle_WhileEveryMatchIsChosen_LeavesItChosen()
    {
        TransactionChoice choice = new();
        choice.Start();
        choice.ChooseAllMatching();

        choice.Toggle(Supermarket);

        await Assert.That(choice.IsChosen(Supermarket)).IsTrue();
        await Assert.That(choice.TickedCount).IsEqualTo(0);
    }

    [Test]
    public async Task Clear_WhileChoosing_UnticksThemButKeepsChoosing()
    {
        TransactionChoice choice = new();
        choice.Start();
        choice.Toggle(Supermarket);
        choice.ChooseAllMatching();

        choice.Clear();

        await Assert.That(choice.Choosing).IsTrue();
        await Assert.That(choice.AllMatching).IsFalse();
        await Assert.That(choice.IsChosen(Supermarket)).IsFalse();
    }

    [Test]
    public async Task Stop_AfterTicking_StopsChoosingWithNoneChosen()
    {
        TransactionChoice choice = new();
        choice.Start();
        choice.Toggle(Supermarket);

        choice.Stop();

        await Assert.That(choice.Choosing).IsFalse();
        await Assert.That(choice.TickedCount).IsEqualTo(0);
    }

    [Test]
    public async Task Count_EveryMatchChosen_IsHowManyMatch()
    {
        TransactionChoice choice = new();
        choice.Start();
        choice.Toggle(Supermarket);
        choice.ChooseAllMatching();

        await Assert.That(choice.Count(248)).IsEqualTo(248);
        await Assert.That(choice.Count(null)).IsEqualTo(0);
    }

    [Test]
    public async Task For_SomeTicked_IsForThoseTransactions()
    {
        TransactionChoice choice = new();
        choice.Start();
        choice.Toggle(Supermarket);
        choice.Toggle(Cafe);

        ChangeTransactions request = choice.For(AddTags, new FilterTransactions());

        await Assert.That(request.TransactionIds).IsEquivalentTo([Supermarket.TransactionId, Cafe.TransactionId]);
        await Assert.That(request.Filter).IsNull();
        await Assert.That(request.TagIds).IsEquivalentTo(AddTags.TagIds);
    }

    [Test]
    public async Task For_EveryMatchChosen_IsForTheFilters()
    {
        TransactionChoice choice = new();
        choice.Start();
        choice.ChooseAllMatching();
        FilterTransactions filter = new() { SearchTerm = "Supermarket" };

        ChangeTransactions request = choice.For(AddTags, filter);

        await Assert.That(request.Filter).IsSameReferenceAs(filter);
        await Assert.That(request.Change).IsEqualTo(BulkChange.AddTags);
    }
}
