using Bunit;
using FinanceTracker.Client.Common;
using FinanceTracker.Client.Components.Common;
using FinanceTracker.Contracts.Account;
using FinanceTracker.Contracts.Services;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Client.Common;

public class OtherCurrenciesNoteTests : ComponentTestBase
{
    private readonly IAccountService _accountService = Substitute.For<IAccountService>();
    private readonly ApplicationState _applicationState = new();

    public OtherCurrenciesNoteTests() => Services.AddSingleton(_accountService);

    [Test]
    public async Task Render_EveryAccountInTheAppsCurrency_SaysNothing()
    {
        // Arrange
        using CultureScope culture = new("en-GB");
        Accounts("GBP", "GBP");

        // Act
        IRenderedComponent<OtherCurrenciesNote> cut = Render();

        // Assert
        await Assert.That(cut.Markup.Trim()).IsEmpty();
    }

    [Test]
    public async Task Render_AccountsInOtherCurrencies_SaysTheyArentCounted()
    {
        // Arrange
        using CultureScope culture = new("en-GB");
        Accounts("GBP", "USD", "EUR");

        // Act
        IRenderedComponent<OtherCurrenciesNote> cut = Render();

        // Assert
        cut.WaitForAssertion(() => cut.Find(".ft-other-currencies"));

        await Assert.That(cut.Find(".ft-other-currencies").TextContent.Trim())
            .IsEqualTo("Money in EUR and USD isn't counted, as it isn't converted to GBP.");
    }

    [Test]
    public async Task Synced_AnAccountInAnotherCurrencyAdded_SaysIt()
    {
        // Arrange
        using CultureScope culture = new("en-GB");

        _accountService.GetAccountsAndMostRecentTransactionsAsync(0, Arg.Any<CancellationToken>())
            .Returns(_ => new[] { Account("GBP") }.ToAsyncEnumerable(),
                _ => new[] { Account("GBP"), Account("EUR") }.ToAsyncEnumerable());

        IRenderedComponent<OtherCurrenciesNote> cut = Render();

        // Act
        await cut.InvokeAsync(_applicationState.NotifySyncedAsync);

        // Assert
        cut.WaitForAssertion(() => cut.Find(".ft-other-currencies"));
        await Assert.That(cut.Markup).Contains("Money in EUR");
    }

    private void Accounts(params string[] currencies) =>
        _accountService.GetAccountsAndMostRecentTransactionsAsync(0, Arg.Any<CancellationToken>())
            .Returns(_ => currencies.Select(Account).ToAsyncEnumerable());

    private static AccountAndTransactions Account(string currency) => new()
    {
        AccountId = Guid.NewGuid(),
        AccountName = "Current",
        ProviderName = "Bank one",
        Logo = [],
        AccountType = "TRANSACTION",
        AccountBalance = 100m,
        AvailableBalance = 100m,
        Currency = currency
    };

    private IRenderedComponent<OtherCurrenciesNote> Render() =>
        Render<OtherCurrenciesNote>(p => p.AddCascadingValue(_applicationState));
}
