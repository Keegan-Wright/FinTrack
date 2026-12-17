using Bunit;
using FinanceTracker.Client.Components.Transactions;
using Microsoft.AspNetCore.Components;

namespace FinanceTracker.Tests.Unit.Client.Transactions;

public class TransactionFiltersTests : ComponentTestBase
{
    [Test]
    [Arguments(new[] { "GBP" }, false)]
    [Arguments(new[] { "GBP", "EUR" }, true)]
    public async Task Render_OffersCurrenciesOnlyWithMoreThanOne(string[] currencies, bool offered)
    {
        // Act
        IRenderedComponent<TransactionFilters> cut = Render<TransactionFilters>(p => p
            .Add(x => x.AccountFilterItems, [])
            .Add(x => x.CategoryFilterItems, [])
            .Add(x => x.ProviderFilterItems, [])
            .Add(x => x.TransactionTypeFilterItems, [])
            .Add(x => x.TransactionTagFilterItems, [])
            .Add(x => x.CurrencyFilterItems, currencies.ToList())
            .Add(x => x.SearchTransactions, EventCallback.Factory.Create<ActiveTransactionFilters>(this, _ => { })));

        // Assert
        await Assert.That(cut.Markup.Contains("Currencies", StringComparison.Ordinal)).IsEqualTo(offered);
    }
}
