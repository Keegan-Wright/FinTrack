using MudBlazor;
using FinanceTracker.Client.Components.Transactions;
using FinanceTracker.Contracts.Transactions;
using TUnit.Assertions.Enums;

namespace FinanceTracker.Tests.Unit.Client.Transactions;

public class TransactionFilterLinkTests
{
    private static readonly DateTime Today = new(2026, 5, 20);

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
            .From(TransactionFilterLink.Read("/Transactions#from=2026-05-01&tag=Groceries&text=shop"), Today)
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

    [Test]
    public async Task Write_EveryFilter_IsReadBackTheSame()
    {
        // Arrange
        TransactionFilterLink link = new()
        {
            Period = "last-3-months",
            ProviderIds = [Guid.NewGuid()],
            Categories = ["Bills & utilities"],
            Types = ["DEBIT"],
            BillIds = [Guid.NewGuid()],
            DebtIds = [Guid.NewGuid()],
            SavingsGoalIds = [Guid.NewGuid()]
        };

        // Act
        TransactionFilterLink read = TransactionFilterLink.Read(link.Write());

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(read.Period).IsEqualTo("last-3-months");
            await Assert.That(read.ProviderIds).IsEquivalentTo(link.ProviderIds);
            await Assert.That(read.Categories).IsEquivalentTo(link.Categories);
            await Assert.That(read.Types).IsEquivalentTo(link.Types);
            await Assert.That(read.BillIds).IsEquivalentTo(link.BillIds);
            await Assert.That(read.DebtIds).IsEquivalentTo(link.DebtIds);
            await Assert.That(read.SavingsGoalIds).IsEquivalentTo(link.SavingsGoalIds);
            await Assert.That(read.IsEmpty).IsFalse();
        }
    }

    [Test]
    public async Task Write_Period_LeavesOutTheDates()
    {
        // Arrange
        TransactionFilterLink link = new() { Period = "this-month", From = new DateOnly(2026, 5, 1) };

        // Act
        string written = link.Write();

        // Assert
        await Assert.That(written).IsEqualTo("#period=this-month");
    }

    [Test]
    public async Task ToLink_QuickPick_KeepsItsPeriod_AndOpensFromToday()
    {
        // Arrange, last 3 months picked on one day
        DateRange picked = DateRangePresets.For(Today).Single(x => x.Label == "Last 3 months").Range;
        ActiveTransactionFilters filters = ActiveTransactionFilters.None with { DateRange = picked };

        // Act, and opened a month later
        string link = filters.ToLink().Write();
        DateTime later = Today.AddMonths(1);
        ActiveTransactionFilters opened = ActiveTransactionFilters.From(TransactionFilterLink.Read(link), later);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(link).IsEqualTo("#period=last-3-months");
            await Assert.That(opened.DateRange!.Start).IsEqualTo(later.AddMonths(-3));
            await Assert.That(opened.DateRange.End).IsEqualTo(later);
        }
    }

    [Test]
    public async Task ToLink_ChosenDates_KeepsTheDays()
    {
        // Arrange
        ActiveTransactionFilters filters = ActiveTransactionFilters.None with
        {
            DateRange = new DateRange(new DateTime(2026, 4, 1), new DateTime(2026, 4, 30)),
            TransactionTags = ["Bills"],
            SearchTerm = "  energy "
        };

        // Act
        string link = filters.ToLink().Write();

        // Assert
        await Assert.That(link).IsEqualTo("#from=2026-04-01&to=2026-04-30&tag=Bills&text=energy");
    }

    [Test]
    public async Task From_UnknownPeriod_IsAnyTime()
    {
        // Act
        ActiveTransactionFilters opened =
            ActiveTransactionFilters.From(TransactionFilterLink.Read("#period=fortnight"), Today);

        // Assert
        await Assert.That(opened.DateRange).IsNull();
    }
}
