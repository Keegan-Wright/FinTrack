using Bunit;
using FinanceTracker.Client.Common;
using FinanceTracker.Client.Components.Accounts;
using FinanceTracker.Client.Pages.Money;
using FinanceTracker.Contracts.Account;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Contracts.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Client.Accounts;

public class YourAccountsTests : ComponentTestBase
{
    private readonly IAccountService _accountService = Substitute.For<IAccountService>();
    private readonly INetWorthService _netWorthService = Substitute.For<INetWorthService>();
    private readonly ApplicationState _applicationState = new();

    public YourAccountsTests()
    {
        AddBunitPersistentComponentState();
        Services.AddSingleton(_accountService);
        Services.AddSingleton(_netWorthService);

        Services.AddSingleton<TimeProvider>(new FixedTimeProvider(new DateTime(2026, 11, 4, 12, 0, 0,
            DateTimeKind.Utc)));

        _netWorthService.GetBalanceHistoriesAsync(Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<AccountBalanceHistory>());

        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
    }

    [Test]
    public async Task Synced_ShowsTheNewBalances()
    {
        // Arrange
        using CultureScope culture = new();

        _accountService.GetAccountsAndMostRecentTransactionsAsync(5, Arg.Any<CancellationToken>())
            .Returns(_ => new[] { Account(100m) }.ToAsyncEnumerable(),
                _ => new[] { Account(250m) }.ToAsyncEnumerable());

        IRenderedComponent<YourAccounts> cut = Render<YourAccounts>(p => p.AddCascadingValue(_applicationState));
        cut.WaitForState(() => cut.Markup.Contains("£100.00"));

        // Act
        await cut.InvokeAsync(_applicationState.NotifySyncedAsync);

        // Assert
        cut.WaitForState(() => cut.Markup.Contains("£250.00"));
        _netWorthService.Received(2).GetBalanceHistoriesAsync(Arg.Any<DateOnly>(), Arg.Any<CancellationToken>());
        await Assert.That(cut.Markup).DoesNotContain("£100.00");
    }

    [Test]
    public async Task Render_AccountsAtTwoBanks_GroupsThemByBankWithTheLargestFirst()
    {
        // Arrange
        using CultureScope culture = new();

        Accounts(Account(50m, "Savings", "Bank one"), Account(900m, "Joint", "Bank two"),
            Account(100m, "Current", "Bank one"));

        // Act
        IRenderedComponent<YourAccounts> cut = RenderPage();

        // Assert
        cut.WaitForState(() => cut.FindAll(".ft-provider").Count == 2);

        using (Assert.Multiple())
        {
            await Assert.That(Headers(cut)).IsEquivalentTo(["Bank two", "Bank one"],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That(cut.FindAll(".ft-provider")[1].TextContent).Contains("2 accounts · £150.00");

            await Assert.That(AccountsUnder(cut, 1)).IsEquivalentTo(["Current", "Savings"],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);
        }
    }

    [Test]
    public async Task Render_AccountInAnotherCurrency_TotalsEachCurrencyApart()
    {
        // Arrange
        using CultureScope culture = new("en-GB");

        Accounts(Account(100m, "Current", "Bank one"), Account(40m, "Travel", "Bank one", currency: "EUR"),
            Account(900m, "Joint", "Bank two"));

        // Act
        IRenderedComponent<YourAccounts> cut = RenderPage();

        // Assert
        cut.WaitForState(() => cut.FindAll(".ft-provider").Count == 2);

        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("3 accounts · £1,000.00 · EUR 40.00 in total");
            await Assert.That(cut.FindAll(".ft-provider")[1].TextContent).Contains("2 accounts · £100.00 · EUR 40.00");
        }
    }

    [Test]
    public async Task Collapse_HidesTheBanksAccountsAndKeepsThemHiddenNextTime()
    {
        // Arrange
        Accounts(Account(100m, "Current", "Bank one"), Account(900m, "Joint", "Bank two"));
        IRenderedComponent<YourAccounts> cut = RenderPage();
        cut.WaitForState(() => cut.FindAll(".ft-provider").Count == 2);

        // Act
        await cut.InvokeAsync(() => HeaderOf(cut, "Bank one").Click());
        await DisposeComponentsAsync();
        IRenderedComponent<YourAccounts> again = RenderPage();
        again.WaitForState(() => again.FindAll(".ft-provider").Count == 2);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(HeaderOf(again, "Bank one").GetAttribute("aria-expanded"))
                .IsEqualTo("false");

            await Assert.That(AccountsUnder(again, 1)).IsEmpty();
            await Assert.That(AccountsUnder(again, 0)).IsEquivalentTo(["Joint"]);
        }
    }

    [Test]
    public async Task Render_AJointAccount_SaysWhoWithRatherThanWhoSharesIt()
    {
        // Arrange
        Accounts(Account(900m, "Joint", "Bank one", sharedBy: "Sam Taylor", jointWith: "Sam Taylor"),
            Account(50m, "Savings", "Bank one", sharedBy: "Sam Taylor"));

        // Act
        IRenderedComponent<YourAccounts> cut = RenderPage();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Joint with Sam Taylor");

            await Assert.That(cut.FindAll(".mud-typography-caption").Count(static x =>
                x.TextContent.Trim() == "Shared by Sam Taylor")).IsEqualTo(1);
        }
    }

    [Test]
    public async Task Render_MoneyPendingOut_ShowsTheBalanceAfterPending()
    {
        // Arrange
        using CultureScope culture = new();
        Accounts(Account(500m, pendingOut: 40m));

        // Act
        IRenderedComponent<YourAccounts> cut = RenderPage();

        // Assert
        cut.WaitForState(() => cut.Markup.Contains("£460.00"));
        await Assert.That(cut.Markup).Contains("After pending");
    }

    [Test]
    public async Task Render_NothingPending_HasNoBalanceAfterPending()
    {
        // Arrange
        using CultureScope culture = new();
        Accounts(Account(500m));

        // Act
        IRenderedComponent<YourAccounts> cut = RenderPage();

        // Assert
        cut.WaitForState(() => cut.Markup.Contains("£500.00"));
        await Assert.That(cut.Markup).DoesNotContain("After pending");
    }

    private void Accounts(params AccountAndTransactions[] accounts) =>
        _accountService.GetAccountsAndMostRecentTransactionsAsync(5, Arg.Any<CancellationToken>())
            .Returns(_ => accounts.ToAsyncEnumerable());

    private IRenderedComponent<YourAccounts> RenderPage() =>
        Render<YourAccounts>(p => p.AddCascadingValue(_applicationState));

    private static List<string> Headers(IRenderedComponent<YourAccounts> cut) =>
        cut.FindAll(".ft-provider__name .mud-typography-subtitle1").Select(static x => x.TextContent.Trim()).ToList();

    /// <summary>
    /// The account names shown under the <paramref name="index"/>th bank.
    /// </summary>
    // The header that opens and closes a bank's accounts, named by the bank it shows
    private static AngleSharp.Dom.IElement HeaderOf(IRenderedComponent<YourAccounts> cut, string bank) =>
        cut.FindAll(".ft-provider__header").Single(x => x.TextContent.Contains(bank, StringComparison.Ordinal));

    private static List<string> AccountsUnder(IRenderedComponent<YourAccounts> cut, int index) =>
        cut.FindAll(".ft-provider")[index].QuerySelectorAll(".ft-account-heading .mud-typography-subtitle1")
            .Select(static x => x.TextContent.Trim()).ToList();

    [Test]
    public async Task SavingsSwitch_Turned_SavesIt()
    {
        // Arrange
        AccountAndTransactions pot = Account(100m, name: "Pot", canChangeSavings: true);

        _accountService.GetAccountsAndMostRecentTransactionsAsync(5, Arg.Any<CancellationToken>())
            .Returns(_ => new[] { pot }.ToAsyncEnumerable());

        IRenderedComponent<YourAccounts> cut = RenderPage();

        // Act
        await cut.Find("input[aria-label='Pot is a savings account']").ChangeAsync(new ChangeEventArgs { Value =
            true });

        // Assert
        await _accountService.Received(1).ChangeSavingsAsync(pot.AccountId,
            Arg.Is<ChangeAccountSavings>(static x => x.IsSavings), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task IsaSwitch_Turned_SavesIt()
    {
        // Arrange
        AccountAndTransactions isa = Account(100m, name: "Cash ISA", canChangeSavings: true);

        _accountService.GetAccountsAndMostRecentTransactionsAsync(5, Arg.Any<CancellationToken>())
            .Returns(_ => new[] { isa }.ToAsyncEnumerable());

        IRenderedComponent<YourAccounts> cut = RenderPage();

        // Act
        await cut.Find("input[aria-label='Cash ISA is an ISA']").ChangeAsync(new ChangeEventArgs { Value = true });

        // Assert
        await _accountService.Received(1).ChangeIsaAsync(isa.AccountId, Arg.Is<ChangeAccountIsa>(static x => x.IsIsa),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task SavingsSwitch_CantChange_IsntShown()
    {
        // Arrange
        _accountService.GetAccountsAndMostRecentTransactionsAsync(5, Arg.Any<CancellationToken>())
            .Returns(_ => new[] { Account(100m, sharedBy: "Someone") }.ToAsyncEnumerable());

        // Act
        IRenderedComponent<YourAccounts> cut = RenderPage();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.FindAll("input[aria-label$='is a savings account']")).IsEmpty();
            await Assert.That(cut.FindAll("input[aria-label$='is an ISA']")).IsEmpty();
        }
    }

    private static AccountAndTransactions Account(decimal balance, string name = "Current",
        string provider = "Bank one", string? sharedBy = null, string? jointWith = null,
        decimal pendingOut = 0m, bool canChangeSavings = false, string currency = "GBP") => new()
    {
        Currency = currency,
        CanChangeSavings = canChangeSavings,
        SharedBy = sharedBy,
        JointWith = jointWith,
        AccountId = Guid.NewGuid(),
        AccountName = name,
        ProviderName = provider,
        Logo = [],
        AccountType = "TRANSACTION",
        AccountBalance = balance,
        AvailableBalance = balance,
        PendingOut = pendingOut,
        BalanceAfterPending = balance - pendingOut
    };

    [Test]
    [Arguments("CREDIT_CARD", "1000", "Credit Card · ending 1000")]
    [Arguments("CREDIT_CARD", null, "Credit Card")]
    [Arguments("TRANSACTION", null, "Transaction")]
    public async Task TypeCaption_AddsACardsEnding(string accountType, string? cardEnding, string expected)
    {
        // Arrange
        AccountAndTransactions account = new()
        {
            AccountName = "Account",
            ProviderName = "Bank one",
            Logo = [],
            AccountType = accountType,
            AccountBalance = 0m,
            AvailableBalance = 0m,
            CardEnding = cardEnding
        };

        // Act
        string caption = AccountCard.TypeCaption(account);

        // Assert
        await Assert.That(caption).IsEqualTo(expected);
    }
}
