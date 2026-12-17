using FinanceTracker.Client.Components.Transactions;
using FinanceTracker.Contracts.Transactions;
using TUnit.Assertions.Enums;

namespace FinanceTracker.Tests.Unit.Client.Transactions;

public class TransactionFilterOptionsTests
{
    [Test]
    public async Task Currencies_EachOnceInUpperCase_Alphabetically()
    {
        // Arrange
        TransactionFilterOptions options = new()
        {
            Accounts = [Account("USD"), Account("gbp"), Account("EUR"), Account("GBP"), Account("")]
        };

        // Act
        List<string> currencies = options.Currencies;

        // Assert
        await Assert.That(currencies).IsEquivalentTo(["EUR", "GBP", "USD"], CollectionOrdering.Matching);
    }

    private static TransactionAccountFilter Account(string currency) =>
        new() { AccountId = Guid.NewGuid(), AccountName = "Account", Currency = currency };
}
