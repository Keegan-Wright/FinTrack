using AngleSharp.Dom;
using Bunit;
using Bunit.TestDoubles;
using FinanceTracker.Client.Common.Modules;
using FinanceTracker.Client.Components.Search;
using FinanceTracker.Client.Layout;
using FinanceTracker.Contracts.Auth;
using FinanceTracker.Contracts.Search;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Client.Search;

/// <summary>
/// The search dialog. It shows recent searches when it opens, and pages, names and transactions as the user types.
/// The keyboard moves through them.
/// </summary>
public class SearchDialogTests : ComponentTestBase
{
    private readonly ISearchService _searchService = Substitute.For<ISearchService>();
    private readonly ITransactionsService _transactionsService = Substitute.For<ITransactionsService>();
    private IRenderedComponent<MudDialogProvider> _dialogs = null!;

    public SearchDialogTests()
    {
        SearchDialog.TypingPause = TimeSpan.Zero;

        _searchService.GetNamesAsync(Arg.Any<CancellationToken>()).Returns([
            new SearchName { Kind = SearchNameKind.Budget, Id = Guid.NewGuid(), Name = "Groceries" },
            new SearchName { Kind = SearchNameKind.Account, Id = Guid.NewGuid(), Name = "Joint" }
        ]);

        _searchService.GetRecentSearchesAsync(Arg.Any<CancellationToken>()).Returns(["coffee", "rent"]);

        _transactionsService.GetTransactionPageAsync(Arg.Any<TransactionPageRequest>(), Arg.Any<CancellationToken>())
            .Returns(new TransactionPage());

        Services.AddSingleton(_searchService);
        Services.AddSingleton(_transactionsService);
    }

    [Test]
    public async Task Opened_ShowsTheRecentSearches()
    {
        // Act
        await OpenAsync();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_dialogs.Markup).Contains(SearchDialog.RecentGroup);

            await Assert.That(Options()).IsEquivalentTo(["coffee", "rent"],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);
        }
    }

    [Test]
    public async Task Clear_ForgetsTheRecentSearches()
    {
        // Arrange
        await OpenAsync();

        // Act
        Button("Clear").Click();

        // Assert
        await _searchService.Received(1).ClearRecentSearchesAsync(Arg.Any<CancellationToken>());

        _dialogs.WaitForAssertion(() =>
        {
            if (_dialogs.Markup.Contains(SearchDialog.RecentGroup, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Still listed");
            }
        });
    }

    [Test]
    public async Task RecentSearch_Clicked_SearchesForItAgain()
    {
        // Arrange
        await OpenAsync();

        // Act
        Option("rent").Click();

        // Assert
        _dialogs.WaitForAssertion(() => _ = Option("Search transactions for \"rent\""));
        await Assert.That(Input().GetAttribute("value")).IsEqualTo("rent");
    }

    [Test]
    public async Task Typing_FindsPagesAndNames()
    {
        // Arrange
        await OpenAsync();

        // Act
        Type("gro");

        // Assert
        _dialogs.WaitForAssertion(() => _ = Option("Groceries"));
        await Assert.That(_dialogs.Markup).Contains("Your things");
    }

    [Test]
    public async Task Typing_FindsTheTopFewTransactions_AndOffersAll()
    {
        // Arrange
        _transactionsService.GetTransactionPageAsync(
                Arg.Is<TransactionPageRequest>(x => x.Filter.SearchTerm == "coffee"), Arg.Any<CancellationToken>())
            .Returns(new TransactionPage
            {
                Transactions = [TransactionAt("COFFEE CO", -3.20m)],
                TotalCount = 12
            });

        await OpenAsync();

        // Act
        Type("coffee");

        // Assert
        _dialogs.WaitForAssertion(() => _ = Option("See all 12 transactions matching \"coffee\""));
        await Assert.That(Options()).Contains("COFFEE CO");

        await _transactionsService.Received().GetTransactionPageAsync(
            Arg.Is<TransactionPageRequest>(x => x.PageSize == SearchDialog.MostTransactions),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Typing_NothingMatches_SaysSo()
    {
        // Arrange
        await OpenAsync();

        // Act
        Type("zzzz");

        // Assert, the transactions page is still offered, in case its search finds more
        _dialogs.WaitForAssertion(() => _ = Option("Search transactions for \"zzzz\""));
        await Assert.That(Options()).IsEquivalentTo(["Search transactions for \"zzzz\""]);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task Typing_AdminPages_OnlyForAdmins(bool admin)
    {
        // Arrange
        await OpenAsync(admin);

        // Act
        Type("automation");

        // Assert
        _dialogs.WaitForAssertion(() => _ = Option("Search transactions for \"automation\""));
        await Assert.That(Options().Contains("Automation")).IsEqualTo(admin);
    }

    [Test]
    public async Task ArrowDownThenEnter_OpensTheSecond_AndRemembersTheSearch()
    {
        // Arrange
        await OpenAsync();
        Type("joint");
        _dialogs.WaitForAssertion(() => _ = Option("Search transactions for \"joint\""));
        List<string> listed = Options();

        // Act
        Input().KeyDown(new KeyboardEventArgs { Key = "ArrowDown" });
        Input().KeyDown(new KeyboardEventArgs { Key = "Enter" });

        // Assert
        NavigationManager navigation = Services.GetRequiredService<NavigationManager>();

        using (Assert.Multiple())
        {
            await Assert.That(listed[0]).IsEqualTo("Joint");
            await Assert.That(navigation.Uri).EndsWith("Transactions#text=joint");
        }

        await _searchService.Received(1).RememberSearchAsync(Arg.Is<RememberSearch>(x => x.Search == "joint"),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task ArrowDown_MovesWhichIsChosen_ForScreenReadersToo()
    {
        // Arrange
        await OpenAsync();

        // Act
        Input().KeyDown(new KeyboardEventArgs { Key = "ArrowDown" });

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(Input().GetAttribute("aria-activedescendant")).IsEqualTo("ft-search-option-1");
            await Assert.That(_dialogs.Find("#ft-search-option-1").GetAttribute("aria-selected")).IsEqualTo("true");
        }
    }

    [Test]
    public async Task Typing_ModuleAction_OfferedWhileAvailable()
    {
        // Arrange
        ISearchAction ask = Substitute.For<ISearchAction>();
        ask.IsAvailableAsync().Returns(true);
        ask.Icon.Returns(Icons.Material.Outlined.AutoAwesome);
        ask.LabelFor("rent").Returns("Ask AI about \"rent\"");
        Services.AddSingleton(ask);
        await OpenAsync();

        // Act
        Type("rent");

        // Assert
        _dialogs.WaitForAssertion(() => _ = Option("Ask AI about \"rent\""));
    }

    private async Task OpenAsync(bool admin = false)
    {
        // Once services are in, as these read them
        BunitAuthorizationContext authorization = AddAuthorization();
        authorization.SetAuthorized("someone");

        if (admin)
        {
            authorization.SetRoles(FinTrackRoles.Admin);
        }

        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));

        Render<MudPopoverProvider>();
        _dialogs = Render<MudDialogProvider>();
        IDialogService dialogService = Services.GetRequiredService<IDialogService>();
        await _dialogs.InvokeAsync(() => dialogService.ShowAsync<SearchDialog>("Search", SearchButton.Options));
        _dialogs.WaitForAssertion(() => _ = Input());
    }

    private void Type(string query) => Input().Input(query);

    private IElement Input() => _dialogs.Find("#ft-search-input");

    private List<string> Options() =>
        _dialogs.FindAll("[role=option] .ft-list__main > :first-child")
            .Select(static x => x.TextContent.Trim())
            .ToList();

    private IElement Option(string title) =>
        _dialogs.FindAll("[role=option]")
            .Single(x => x.QuerySelector(".ft-list__main > :first-child")!.TextContent.Trim() == title);

    private IElement Button(string text) =>
        _dialogs.FindAll("button").Single(x => x.TextContent.Trim() == text);

    private static Transaction TransactionAt(string description, decimal amount) => new()
    {
        TransactionId = Guid.NewGuid(),
        Description = description,
        TransactionType = "DEBIT",
        TransactionCategory = "PURCHASE",
        Amount = amount,
        Currency = "GBP",
        TransactionTime = new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc),
        Pending = false,
        Tags = []
    };
}
