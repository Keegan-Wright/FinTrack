using Bunit;
using FinanceTracker.Client.Common;
using FinanceTracker.Client.Components.Transactions;
using FinanceTracker.Client.Pages.Money;
using FinanceTracker.Contracts.Bills;
using FinanceTracker.Contracts.Classifications;
using FinanceTracker.Contracts.Debts;
using FinanceTracker.Contracts.MoneyOwed;
using FinanceTracker.Contracts.SavedViews;
using FinanceTracker.Contracts.SavingsGoals;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Contracts.Validation;
using FluentValidation;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace FinanceTracker.Tests.Unit.Client.Transactions;

public class YourTransactionsPageTests : ComponentTestBase
{
    private readonly IAssetsService _assetsService = Substitute.For<IAssetsService>();
    private readonly List<FinanceTracker.Contracts.Assets.Asset> _assets = [];

    private readonly ITransactionsService _transactionsService = Substitute.For<ITransactionsService>();
    private readonly IClassificationService _classificationService = Substitute.For<IClassificationService>();
    private readonly IExportsService _exportsService = Substitute.For<IExportsService>();
    private readonly IMoneyOwedService _moneyOwedService = Substitute.For<IMoneyOwedService>();
    private readonly ISavedViewsService _savedViewsService = Substitute.For<ISavedViewsService>();
    private readonly IBulkChangesService _bulkChangesService = Substitute.For<IBulkChangesService>();
    private readonly IDocumentsService _documentsService = Substitute.For<IDocumentsService>();
    private readonly ApplicationState _applicationState = new();
    private readonly List<IBrowserViewportObserver> _viewportObservers = [];

    public YourTransactionsPageTests()
    {
        AddBunitPersistentComponentState();

        IBillsService billsService = Substitute.For<IBillsService>();
        billsService.GetBillsAsync(Arg.Any<CancellationToken>()).Returns(AsyncEnumerable.Empty<Bill>());
        IDebtsService debtsService = Substitute.For<IDebtsService>();
        debtsService.GetDebtsAsync(Arg.Any<CancellationToken>()).Returns(AsyncEnumerable.Empty<Debt>());
        ISavingsGoalsService goalsService = Substitute.For<ISavingsGoalsService>();
        goalsService.GetSavingsGoalsAsync(Arg.Any<CancellationToken>()).Returns(AsyncEnumerable.Empty<SavingsGoal>());

        _transactionsService.GetAccountsForTransactionFiltersAsync(Arg.Any<CancellationToken>())
            .Returns(AsyncEnumerable.Empty<TransactionAccountFilter>());

        _transactionsService.GetProvidersForTransactionFiltersAsync(Arg.Any<CancellationToken>())
            .Returns(AsyncEnumerable.Empty<TransactionProviderFilter>());

        _transactionsService.GetTypesForTransactionFiltersAsync(Arg.Any<CancellationToken>())
            .Returns(AsyncEnumerable.Empty<TransactionTypeFilter>());

        _transactionsService.GetCategoriesForTransactionFiltersAsync(Arg.Any<CancellationToken>())
            .Returns(AsyncEnumerable.Empty<TransactionCategoryFilter>());

        _transactionsService.GetTagsForTransactionFiltersAsync(Arg.Any<CancellationToken>())
            .Returns(AsyncEnumerable.Empty<TransactionTagFilter>());

        _classificationService.GetAllCustomClassificationsAsync(Arg.Any<CancellationToken>())
            .Returns(AsyncEnumerable.Empty<Classification>());

        Services.AddSingleton(_transactionsService);
        Services.AddSingleton(_classificationService);
        Services.AddSingleton(_exportsService);
        Services.AddSingleton(_moneyOwedService);
        _savedViewsService.GetSavedViewsAsync(Arg.Any<CancellationToken>()).Returns([]);
        Services.AddSingleton(_savedViewsService);
        Services.AddSingleton(_bulkChangesService);
        Services.AddSingleton(_documentsService);
        Services.AddScoped<IValidator<SaveSavedView>, SaveSavedViewValidator>();
        Services.AddSingleton(Substitute.For<IHouseholdMemberService>());
        Services.AddScoped<IValidator<ExpectMoneyBack>, ExpectMoneyBackValidator>();
        Services.AddScoped<IValidator<ChangeTransactionNote>, ChangeTransactionNoteValidator>();

        Services.AddSingleton<TimeProvider>(new FixedTimeProvider(new DateTime(2026, 11, 4, 12, 0, 0,
            DateTimeKind.Utc)));

        Services.AddSingleton(Substitute.For<ITransfersService>());
        Services.AddSingleton(billsService);
        Services.AddSingleton(debtsService);

        _assetsService.GetAssetsAsync(Arg.Any<CancellationToken>())
            .Returns(_ => _assets.ToAsyncEnumerable());

        Services.AddSingleton(_assetsService);
        Services.AddSingleton(goalsService);

        // The window's size, set by each test, see ResizeAsync
        IBrowserViewportService viewport = Substitute.For<IBrowserViewportService>();

        viewport.SubscribeAsync(Arg.Any<IBrowserViewportObserver>(), Arg.Any<bool>())
            .Returns(call =>
            {
                _viewportObservers.Add(call.Arg<IBrowserViewportObserver>());
                return Task.CompletedTask;
            });

        // MudHidden asks whether the window is at the breakpoint it hides at, only phones are here
        viewport.IsBreakpointWithinReferenceSizeAsync(Arg.Any<Breakpoint>(), Arg.Any<Breakpoint>())
            .Returns(static call => call.ArgAt<Breakpoint>(0) == call.ArgAt<Breakpoint>(1));

        Services.AddSingleton(viewport);
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
    }

    [Test]
    public async Task Opened_WithoutFilters_LoadsTheLast30Days()
    {
        // Arrange
        Show(TransactionListTests.Transaction("Supermarket", -100m));

        // Act
        await RenderPageAsync();

        // Assert, 4 November less 30 days, through to the end of today
        await _transactionsService.Received(1).GetTransactionPageAsync(
            Arg.Is<TransactionPageRequest>(static x =>
                x.Filter.FromDate == new DateTime(2026, 10, 5, 0, 0, 0, DateTimeKind.Utc) &&
                x.Filter.ToDate!.Value.Date == new DateTime(2026, 11, 4) && x.Page == 0 && x.Sorts.Count == 0),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Phone_LoadsTheFirstPageOnceShown()
    {
        // Arrange, 55 match
        List<Transaction> all = Enumerable.Range(0, 55)
            .Select(static x => TransactionListTests.Transaction($"Shop {x}", -1m))
            .ToList();

        _transactionsService.GetTransactionPageAsync(Arg.Any<TransactionPageRequest>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                TransactionPageRequest request = call.Arg<TransactionPageRequest>();
                return new TransactionPage
                {
                    Transactions = all.Skip(request.Page * request.PageSize).Take(request.PageSize).ToList(),
                    TotalCount = all.Count
                };
            });

        // Act
        IRenderedComponent<YourTransactions> cut =
            Render<YourTransactions>(p => p.AddCascadingValue(_applicationState));

        await ResizeAsync(cut, Breakpoint.Xs, 390);

        // Assert
        cut.WaitForElement(".ft-transaction");

        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("55 transactions");
            await Assert.That(cut.Find(".ft-transaction").TextContent).Contains("Shop 0");

            await _transactionsService.Received().GetTransactionPageAsync(
                Arg.Is<TransactionPageRequest>(static x => x.Page == 0 && x.PageSize == TransactionPages.PageSize),
                Arg.Any<CancellationToken>());
        }
    }

    [Test]
    public async Task Grid_SortedByAColumn_AsksTheServerSortedSo()
    {
        // Arrange
        Show(TransactionListTests.Transaction("Supermarket", -100m));
        IRenderedComponent<YourTransactions> cut = await RenderPageAsync();
        _transactionsService.ClearReceivedCalls();

        // Act
        AngleSharp.Dom.IElement header = cut.FindAll(".sortable-column-header")
            .Single(static x => x.TextContent.Trim() == "Description");

        await header.ClickAsync(new());

        // Assert
        cut.WaitForAssertion(() => _transactionsService.Received(1).GetTransactionPageAsync(
            Arg.Is<TransactionPageRequest>(static x =>
                x.Page == 0 && x.Sorts.Count == 1 && x.Sorts[0].Column == TransactionSortColumn.Description &&
                !x.Sorts[0].Descending),
            Arg.Any<CancellationToken>()));

        await Assert.That(cut.Markup).Contains("Actions for Supermarket");
    }

    [Test]
    public async Task Link_WithATagOnly_SearchesAllTime()
    {
        // Arrange, e.g. from a tag's page, which wants every transaction with it
        Show(TransactionListTests.Transaction("Supermarket", -100m));
        Services.GetRequiredService<NavigationManager>().NavigateTo("/Transactions#tag=Groceries");

        // Act
        await RenderPageAsync();

        // Assert
        await _transactionsService.Received(1).GetTransactionPageAsync(
            Arg.Is<TransactionPageRequest>(static x => x.Filter.FromDate == null && x.Filter.ToDate == null),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Link_WithFilters_OpensWithThemChosenAndApplied()
    {
        // Arrange
        Show(TransactionListTests.Transaction("Supermarket", -100m));

        Services.GetRequiredService<NavigationManager>()
            .NavigateTo("/Transactions#from=2026-05-01&to=2026-05-31&tag=Groceries&text=Super");

        // Act
        IRenderedComponent<YourTransactions> cut = await RenderPageAsync();

        // Assert
        await _transactionsService.Received(1).GetTransactionPageAsync(
            Arg.Is<TransactionPageRequest>(static x => x.Filter.Tags!.Single() == "Groceries" &&
                                                       x.Filter.SearchTerm == "Super" &&
                                                       x.Filter.FromDate ==
                                                       new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc)),
            Arg.Any<CancellationToken>());

        await Assert.That(cut.Find("input[placeholder='Search descriptions and notes']").GetAttribute("value"))
            .IsEqualTo("Super");

        await Assert.That(cut.FindAll("button").Any(static x => x.TextContent.Trim() == "Clear")).IsTrue();
    }

    [Test]
    public async Task Link_FollowedWhileOpen_AppliesItsFilters()
    {
        // Arrange, e.g. search's "See all" from the page itself, which only changes the address
        Show(TransactionListTests.Transaction("Supermarket", -100m));
        Services.GetRequiredService<NavigationManager>().NavigateTo("/Transactions");
        IRenderedComponent<YourTransactions> cut = await RenderPageAsync();

        // Act
        await cut.InvokeAsync(() => Services.GetRequiredService<IPageLinks>().Follow("/Transactions#text=Coffee"));

        // Assert
        cut.WaitForAssertion(() => _transactionsService.Received().GetTransactionPageAsync(
            Arg.Is<TransactionPageRequest>(static x => x.Filter.SearchTerm == "Coffee"),
            Arg.Any<CancellationToken>()));

        await Assert.That(cut.Find("input[placeholder='Search descriptions and notes']").GetAttribute("value"))
            .IsEqualTo("Coffee");
    }

    [Test]
    public async Task Menu_Pending_CantBeSplitYet()
    {
        // Arrange
        Show(TransactionListTests.Transaction("Supermarket", -100m, pending: true));
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<YourTransactions> cut = await RenderPageAsync();

        // Act
        IReadOnlyList<(string Text, bool Disabled)> items = await RowMenu.ItemsAsync(cut, popovers, "Supermarket");

        // Assert
        await Assert.That(items).Contains(("Split once it's settled", true));
    }

    [Test]
    public async Task Menu_Split_OffersToEditOrRemoveItButNotToTag()
    {
        // Arrange
        Show(TransactionListTests.Transaction("Supermarket", -100m, splits:
        [
            new TransactionSplitPart { Amount = -60m, Tag = "Groceries" },
            new TransactionSplitPart { Amount = -40m }
        ]));

        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<YourTransactions> cut = await RenderPageAsync();

        // Act
        IReadOnlyList<(string Text, bool Disabled)> items = await RowMenu.ItemsAsync(cut, popovers, "Supermarket");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(items).Contains(("Edit split", false));
            await Assert.That(items).Contains(("Remove split", false));
            await Assert.That(items.Select(static x => x.Text)).DoesNotContain("Add tags");
        }
    }

    [Test]
    public async Task Split_SavesThePartsAndShowsTheSplit()
    {
        // Arrange
        using CultureScope culture = new();
        Transaction transaction = TransactionListTests.Transaction("Supermarket", -100m);
        Show(transaction);

        _transactionsService.SplitAsync(transaction.TransactionId, Arg.Any<SplitTransaction>(),
                Arg.Any<CancellationToken>())
            .Returns(TransactionListTests.Transaction("Supermarket", -100m, id: transaction.TransactionId, splits:
            [
                new TransactionSplitPart { Amount = -60m },
                new TransactionSplitPart { Amount = -40m }
            ]));

        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        Render<MudSnackbarProvider>();
        IRenderedComponent<YourTransactions> cut = await RenderPageAsync();
        Task splitting = await RowMenu.StartAsync(cut, popovers, "Supermarket", "Split");
        dialogs.WaitForElements(".ft-split__amount input")[0].Input("60");
        dialogs.WaitForState(() => Remaining(dialogs) == "£40.00 left to split");

        // Act
        dialogs.FindAll("button").Single(static x => x.GetAttribute("aria-label") == "Put the rest in part 2").Click();
        dialogs.WaitForState(() => Remaining(dialogs) == "The parts add up");
        dialogs.FindAll("button").Single(static x => x.TextContent.Trim() == "Save").Click();
        await splitting.WaitAsync(TestTimeouts.Wait);

        // Assert
        cut.WaitForAssertion(() => _transactionsService.Received(1).SplitAsync(transaction.TransactionId,
            Arg.Is<SplitTransaction>(x => x.Parts.Select(p => p.Amount).SequenceEqual(new[] { -60m, -40m })),
            Arg.Any<CancellationToken>()));

        cut.WaitForState(() => cut.Markup.Contains("Split 2 ways"));
        await Assert.That(cut.Markup).Contains("Split 2 ways");
    }

    [Test]
    public async Task OpeningASavedView_SearchesWithItsFilters()
    {
        // Arrange
        Show(TransactionListTests.Transaction("Supermarket", -100m));

        _savedViewsService.GetSavedViewsAsync(Arg.Any<CancellationToken>())
            .Returns([new SavedView { Id = Guid.NewGuid(), Name = "Joint bills", Link = "#tag=Bills" }]);

        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<YourTransactions> cut = await RenderPageAsync();

        // Act
        await ChooseViewAsync(cut, popovers, "Views", "Joint bills");

        // Assert, any time as the view has no dates
        cut.WaitForAssertion(() => _transactionsService.Received(1).GetTransactionPageAsync(
            Arg.Is<TransactionPageRequest>(static x =>
                x.Filter.Tags!.SequenceEqual(new[] { "Bills" }) && x.Filter.FromDate == null),
            Arg.Any<CancellationToken>()));

        await Assert.That(cut.FindAll("button").Any(static x => x.TextContent.Trim() == "Joint bills")).IsTrue();
    }

    [Test]
    public async Task SavedViewLink_FollowedWhileOpen_ShowsThatView()
    {
        // Arrange, e.g. a saved view found with search from the page itself
        Show(TransactionListTests.Transaction("Supermarket", -100m));
        Guid viewId = Guid.NewGuid();

        _savedViewsService.GetSavedViewsAsync(Arg.Any<CancellationToken>())
            .Returns([new SavedView { Id = viewId, Name = "Joint bills", Link = "#tag=Bills" }]);

        Services.GetRequiredService<NavigationManager>().NavigateTo("/Transactions");
        IRenderedComponent<YourTransactions> cut = await RenderPageAsync();

        // Act
        await cut.InvokeAsync(() =>
            Services.GetRequiredService<IPageLinks>().Follow($"/Transactions?view={viewId}#tag=Bills"));

        // Assert
        cut.WaitForAssertion(() => _transactionsService.Received(1).GetTransactionPageAsync(
            Arg.Is<TransactionPageRequest>(static x => x.Filter.Tags!.SequenceEqual(new[] { "Bills" })),
            Arg.Any<CancellationToken>()));

        cut.WaitForState(() => cut.FindAll("button").Any(static x => x.TextContent.Trim() == "Joint bills"));
        await Assert.That(cut.FindAll("button").Any(static x => x.TextContent.Trim() == "Joint bills")).IsTrue();
    }

    [Test]
    public async Task SavingAView_KeepsTheFilters_AsTheLast30Days()
    {
        // Arrange
        Show(TransactionListTests.Transaction("Supermarket", -100m));

        _savedViewsService.AddSavedViewAsync(Arg.Any<SaveSavedView>(), Arg.Any<CancellationToken>())
            .Returns(new SavedView { Id = Guid.NewGuid(), Name = "Recent", Link = "#period=last-30-days" });

        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        Render<MudSnackbarProvider>();
        IRenderedComponent<YourTransactions> cut = await RenderPageAsync();
        Task saving = await StartViewAsync(cut, popovers, "Views", "Save as a new view");
        dialogs.WaitForElement("input").Input("Recent");

        // Act
        dialogs.FindAll("button").Single(static x => x.TextContent.Trim() == "OK").Click();
        await saving.WaitAsync(TestTimeouts.Wait);

        // Assert
        cut.WaitForAssertion(() => _savedViewsService.Received(1).AddSavedViewAsync(
            Arg.Is<SaveSavedView>(static x => x.Name == "Recent" && x.Link == "#period=last-30-days"),
            Arg.Any<CancellationToken>()));
    }

    [Test]
    public async Task DraftedView_OffersToSaveItsFiltersUnderItsName_AndTakesItOutOfTheAddress()
    {
        // Arrange
        Show(TransactionListTests.Transaction("Supermarket", -100m));

        _savedViewsService.AddSavedViewAsync(Arg.Any<SaveSavedView>(), Arg.Any<CancellationToken>())
            .Returns(new SavedView { Id = Guid.NewGuid(), Name = "Food",
                Link = "#period=last-3-months&tag=Groceries" });

        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        Render<MudSnackbarProvider>();
        NavigationManager navigation = Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo("/Transactions?saveAs=Food#period=last-3-months&tag=Groceries");

        // Act
        IRenderedComponent<YourTransactions> cut = await RenderPageAsync();
        dialogs.WaitForElement("input");
        string offered = dialogs.Find("input").GetAttribute("value") ?? string.Empty;
        dialogs.FindAll("button").Single(static x => x.TextContent.Trim() == "OK").Click();

        // Assert
        cut.WaitForAssertion(() => _savedViewsService.Received(1).AddSavedViewAsync(
            Arg.Is<SaveSavedView>(static x => x.Name == "Food" && x.Link == "#period=last-3-months&tag=Groceries"),
            Arg.Any<CancellationToken>()));

        using (Assert.Multiple())
        {
            await Assert.That(offered).IsEqualTo("Food");
            await Assert.That(dialogs.Markup).DoesNotContain("Save this drafted view");
            await Assert.That(navigation.Uri).DoesNotContain("saveAs");
            await Assert.That(navigation.Uri).EndsWith("#period=last-3-months&tag=Groceries");
        }
    }

    [Test]
    public async Task SharedView_WithoutChanges_OffersOnlyPinning()
    {
        // Arrange
        Show(TransactionListTests.Transaction("Supermarket", -100m));

        _savedViewsService.GetSavedViewsAsync(Arg.Any<CancellationToken>()).Returns(
        [
            new SavedView
            {
                Id = Guid.NewGuid(), Name = "Their bills", Link = "#tag=Bills", SharedBy = "Sam Smith",
                CanChange = false
            }
        ]);

        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<YourTransactions> cut = await RenderPageAsync();
        await ChooseViewAsync(cut, popovers, "Views", "Their bills");

        // Act
        await cut.FindAll("button").Single(static x => x.TextContent.Trim() == "Their bills").ClickAsync(new());

        List<string> items = popovers.WaitForElements(".mud-popover-open .mud-menu-item")
            .Select(static x => x.TextContent.Trim())
            .ToList();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(items).Contains("Pin to the dashboard");
            await Assert.That(items.Any(static x => x.StartsWith("Rename", StringComparison.Ordinal))).IsFalse();
            await Assert.That(items.Any(static x => x.StartsWith("Delete", StringComparison.Ordinal))).IsFalse();
        }
    }

    [Test]
    public async Task Ticked_ThenTagged_TagsThoseTicked_AndSaysHowMany()
    {
        // Arrange
        Transaction coffee = TransactionListTests.Transaction("Supermarket", -100m);
        Show(coffee);
        Guid treats = Guid.NewGuid();

        _classificationService.GetAllCustomClassificationsAsync(Arg.Any<CancellationToken>())
            .Returns(new[] { new Classification { ClassificationId = treats, Tag = "Treats" } }.ToAsyncEnumerable());

        _bulkChangesService.ChangeAsync(Arg.Any<ChangeTransactions>(), Arg.Any<CancellationToken>())
            .Returns(new ChangedTransactions { Changed = 1 });

        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<MudSnackbarProvider> snackbars = Render<MudSnackbarProvider>();
        IRenderedComponent<YourTransactions> cut = await RenderPageAsync();
        await cut.FindAll("button").Single(static x => x.TextContent.Trim() == "Select").ClickAsync(new());
        cut.WaitForElement("input[aria-label='Select Supermarket']").Change(true);

        // Act
        Task changing = await StartBulkChangeAsync(cut, popovers, "Add tags");
        dialogs.WaitForElements(".mud-checkbox input")[0].Change(true);
        dialogs.WaitForElements("button").Single(static x => x.TextContent.Trim() == "Tag 1").Click();
        await changing.WaitAsync(TestTimeouts.Wait);

        // Assert
        cut.WaitForAssertion(() => _bulkChangesService.Received(1).ChangeAsync(
            Arg.Is<ChangeTransactions>(x => x.Change == BulkChange.AddTags && x.Filter == null &&
                                           x.TransactionIds.SequenceEqual(new[] { coffee.TransactionId }) &&
                                           x.TagIds.SequenceEqual(new[] { treats })),
            Arg.Any<CancellationToken>()));

        snackbars.WaitForState(() => snackbars.Markup.Contains("Tagged 1 transaction"));
        await Assert.That(cut.FindAll("button").Any(static x => x.TextContent.Trim() == "Select")).IsTrue();
    }

    [Test]
    public async Task AllMatching_MarkedAsTransfers_SendsTheFilters()
    {
        // Arrange
        _transactionsService.GetTransactionPageAsync(Arg.Any<TransactionPageRequest>(), Arg.Any<CancellationToken>())
            .Returns(new TransactionPage
            {
                Transactions = [TransactionListTests.Transaction("Supermarket", -100m)], TotalCount = 248
            });

        _bulkChangesService.ChangeAsync(Arg.Any<ChangeTransactions>(), Arg.Any<CancellationToken>())
            .Returns(new ChangedTransactions { Changed = 248 });

        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        Render<MudSnackbarProvider>();

        IRenderedComponent<YourTransactions> cut =
            Render<YourTransactions>(p => p.AddCascadingValue(_applicationState));

        await ResizeAsync(cut, Breakpoint.Lg, 1280);
        cut.WaitForElement("[aria-label='Actions for Supermarket']");
        await cut.FindAll("button").Single(static x => x.TextContent.Trim() == "Select").ClickAsync(new());

        // Act
        await cut.FindAll("button").Single(static x => x.TextContent.Trim() == "Select all 248 matching")
            .ClickAsync(new());

        Task changing = await StartBulkChangeAsync(cut, popovers, "It's a transfer");
        dialogs.WaitForElements("button").Single(static x => x.TextContent.Trim() == "Mark 248").Click();
        await changing.WaitAsync(TestTimeouts.Wait);

        // Assert
        cut.WaitForAssertion(() => _bulkChangesService.Received(1).ChangeAsync(
            Arg.Is<ChangeTransactions>(static x => x.Change == BulkChange.MarkAsTransfer &&
                                                  x.TransactionIds.Count == 0 && x.Filter != null &&
                                                  x.Filter.FromDate != null),
            Arg.Any<CancellationToken>()));
    }

    [Test]
    public async Task ExpectingMoneyBack_WatchesForWhatTheDialogSays()
    {
        // Arrange
        using CultureScope culture = new();
        Transaction transaction = TransactionListTests.Transaction("Supermarket", -60m);
        Show(transaction);

        _moneyOwedService.ExpectAsync(Arg.Any<ExpectMoneyBack>(), Arg.Any<CancellationToken>())
            .Returns(new OwedMoney { Description = "Supermarket", Amount = 30m, From = "Sam" });

        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<MudSnackbarProvider> snackbars = Render<MudSnackbarProvider>();
        IRenderedComponent<YourTransactions> cut = await RenderPageAsync();
        Task expecting = await RowMenu.StartAsync(cut, popovers, "Supermarket", "Expecting money back");

        dialogs.WaitForElements(".mud-input-control")
            .Single(static x => x.QuerySelector("label")?.TextContent.Trim() == "Amount")
            .QuerySelector("input")!.Input("30");

        // Act
        dialogs.FindAll("button").Single(static x => x.TextContent.Trim() == "OK").Click();
        await expecting.WaitAsync(TestTimeouts.Wait);

        // Assert
        cut.WaitForAssertion(() => _moneyOwedService.Received(1).ExpectAsync(
            Arg.Is<ExpectMoneyBack>(x => x.TransactionId == transaction.TransactionId && x.Amount == 30m),
            Arg.Any<CancellationToken>()));

        snackbars.WaitForState(() => snackbars.Markup.Contains("Watching for £30.00 from Sam"));
        await Assert.That(snackbars.Markup).Contains("Watching for £30.00 from Sam");
    }

    [Test]
    public async Task CountsAsInterest_MoneyIn_SavesIt()
    {
        // Arrange
        Transaction transaction = TransactionListTests.Transaction("Supermarket", 7.66m);
        Show(transaction);

        _transactionsService.ChangeInterestAsync(transaction.TransactionId, Arg.Any<ChangeTransactionInterest>(),
                Arg.Any<CancellationToken>())
            .Returns(TransactionListTests.Transaction("Supermarket", 7.66m, id: transaction.TransactionId));

        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        Render<MudSnackbarProvider>();
        IRenderedComponent<YourTransactions> cut = await RenderPageAsync();

        // Act
        await RowMenu.ChooseAsync(cut, popovers, "Supermarket", "Counts as interest");

        // Assert
        await _transactionsService.Received(1).ChangeInterestAsync(transaction.TransactionId,
            Arg.Is<ChangeTransactionInterest>(static x => x.IsInterest), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Menu_MoneyOut_DoesntOfferInterest()
    {
        // Arrange
        Show(TransactionListTests.Transaction("Supermarket", -100m));
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<YourTransactions> cut = await RenderPageAsync();

        // Act
        IReadOnlyList<(string Text, bool Disabled)> items = await RowMenu.ItemsAsync(cut, popovers, "Supermarket");

        // Assert
        await Assert.That(items.Select(static x => x.Text)).DoesNotContain("Counts as interest");
    }

    [Test]
    public async Task RemoveSplit_AsksFirstThenPutsItBackTogether()
    {
        // Arrange
        Transaction transaction = TransactionListTests.Transaction("Supermarket", -100m, splits:
        [
            new TransactionSplitPart { Amount = -60m },
            new TransactionSplitPart { Amount = -40m }
        ]);

        Show(transaction);

        _transactionsService.UnsplitAsync(transaction.TransactionId, Arg.Any<CancellationToken>())
            .Returns(TransactionListTests.Transaction("Supermarket", -100m, id: transaction.TransactionId));

        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        Render<MudSnackbarProvider>();
        IRenderedComponent<YourTransactions> cut = await RenderPageAsync();
        Task removing = await RowMenu.StartAsync(cut, popovers, "Supermarket", "Remove split");

        // Act
        await RowMenu.ConfirmAsync(dialogs, "Remove split");
        await removing.WaitAsync(TestTimeouts.Wait);

        // Assert
        await _transactionsService.Received(1).UnsplitAsync(transaction.TransactionId, Arg.Any<CancellationToken>());
        cut.WaitForState(() => !cut.Markup.Contains("Split 2 ways"));
    }

    [Test]
    public async Task RemoveSplit_WhenItFails_SaysSoAndKeepsTheSplit()
    {
        // Arrange
        Transaction transaction = TransactionListTests.Transaction("Supermarket", -100m, splits:
        [
            new TransactionSplitPart { Amount = -60m },
            new TransactionSplitPart { Amount = -40m }
        ]);

        Show(transaction);

        _transactionsService.UnsplitAsync(transaction.TransactionId, Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("The server didn't answer"));

        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<MudSnackbarProvider> snackbars = Render<MudSnackbarProvider>();
        IRenderedComponent<YourTransactions> cut = await RenderPageAsync();
        Task removing = await RowMenu.StartAsync(cut, popovers, "Supermarket", "Remove split");

        // Act
        await RowMenu.ConfirmAsync(dialogs, "Remove split");
        await removing.WaitAsync(TestTimeouts.Wait);

        // Assert
        snackbars.WaitForState(() => snackbars.Markup.Contains("Couldn't remove the split, try again"));
        await Assert.That(cut.Markup).Contains("Split 2 ways");
    }

    [Test]
    public async Task RemoveTags_OnlyTagOnIt_TakesItOff()
    {
        // Arrange
        Transaction coffee = TransactionListTests.Transaction("Supermarket", -100m);
        coffee.CustomTags = ["Treats"];
        coffee.Tags = ["Food", "Treats"];
        Show(coffee);
        Guid treats = Guid.NewGuid();

        _classificationService.GetAllCustomClassificationsAsync(Arg.Any<CancellationToken>())
            .Returns(new[]
            {
                new Classification { ClassificationId = treats, Tag = "Treats" },
                new Classification { ClassificationId = Guid.NewGuid(), Tag = "Bills" }
            }.ToAsyncEnumerable());

        _bulkChangesService.ChangeAsync(Arg.Any<ChangeTransactions>(), Arg.Any<CancellationToken>())
            .Returns(new ChangedTransactions { Changed = 1 });

        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<MudSnackbarProvider> snackbars = Render<MudSnackbarProvider>();
        IRenderedComponent<YourTransactions> cut = await RenderPageAsync();

        // Act
        Task removing = await RowMenu.StartAsync(cut, popovers, "Supermarket", "Remove tags");

        IReadOnlyList<string> offered = dialogs.WaitForElements(".mud-checkbox")
            .Select(static x => x.TextContent.Trim()).ToList();

        dialogs.WaitForElements("button").Single(static x => x.TextContent.Trim() == "OK").Click();
        await removing.WaitAsync(TestTimeouts.Wait);

        // Assert
        cut.WaitForAssertion(() => _bulkChangesService.Received(1).ChangeAsync(
            Arg.Is<ChangeTransactions>(x => x.Change == BulkChange.RemoveTags &&
                                           x.TransactionIds.SequenceEqual(new[] { coffee.TransactionId }) &&
                                           x.TagIds.SequenceEqual(new[] { treats })),
            Arg.Any<CancellationToken>()));

        snackbars.WaitForState(() => snackbars.Markup.Contains("Tags removed"));

        using (Assert.Multiple())
        {
            await Assert.That(offered).IsEquivalentTo(["Treats"]);
            await Assert.That(coffee.CustomTags).IsEmpty();
            await Assert.That(coffee.Tags).IsEquivalentTo(["Food"]);
        }
    }

    [Test]
    public async Task EditNote_Written_SavesIt_AndShowsItUnderTheDescription()
    {
        // Arrange
        Transaction shop = TransactionListTests.Transaction("Supermarket", -100m);
        Show(shop);
        Transaction noted = TransactionListTests.Transaction("Supermarket", -100m, id: shop.TransactionId);
        noted.Note = "Birthday present";

        _transactionsService.ChangeNoteAsync(shop.TransactionId, Arg.Any<ChangeTransactionNote>(),
                Arg.Any<CancellationToken>())
            .Returns(noted);

        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        Render<MudSnackbarProvider>();
        IRenderedComponent<YourTransactions> cut = await RenderPageAsync();

        // Act
        Task editing = await RowMenu.StartAsync(cut, popovers, "Supermarket", "Add note");
        dialogs.WaitForElement("textarea").Input("Birthday present");
        dialogs.WaitForElements("button").Single(static x => x.TextContent.Trim() == "OK").Click();
        await editing.WaitAsync(TestTimeouts.Wait);

        // Assert
        await _transactionsService.Received(1).ChangeNoteAsync(shop.TransactionId,
            Arg.Is<ChangeTransactionNote>(static x => x.Note == "Birthday present"), Arg.Any<CancellationToken>());

        cut.WaitForState(() => cut.FindAll(".ft-transactions__note").Any(static x =>
            x.TextContent.Trim() == "Birthday present"));
    }

    [Test]
    public async Task ReturnOrWarranty_Saved_ShowsTheDatesOnTheRow()
    {
        // Arrange
        using CultureScope culture = new();
        Transaction shop = TransactionListTests.Transaction("Supermarket", -49.99m);
        Show(shop);

        _transactionsService.ChangePurchaseDatesAsync(shop.TransactionId, Arg.Any<ChangePurchaseDates>(),
                Arg.Any<CancellationToken>())
            .Returns(TransactionListTests.Transaction("Supermarket", -49.99m, id: shop.TransactionId,
                returnBy: new DateOnly(2026, 11, 3)));

        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        Render<MudSnackbarProvider>();
        IRenderedComponent<YourTransactions> cut = await RenderPageAsync();

        // Act
        Task changing = await RowMenu.StartAsync(cut, popovers, "Supermarket", "Add return or warranty");
        dialogs.WaitForElements("button").Single(static x => x.TextContent.Trim() == "OK").Click();
        await changing.WaitAsync(TestTimeouts.Wait);

        // Assert
        await _transactionsService.Received(1).ChangePurchaseDatesAsync(shop.TransactionId,
            Arg.Any<ChangePurchaseDates>(), Arg.Any<CancellationToken>());

        cut.WaitForState(() => cut.Markup.Contains("Return by 3 Nov 2026", StringComparison.Ordinal));
    }

    [Test]
    public async Task Document_Added_ShowsWhatItIsOnTheRow()
    {
        // Arrange
        Transaction shop = TransactionListTests.Transaction("Supermarket", -49.99m);
        Show(shop);
        _documentsService.GetDocumentsAsync(shop.TransactionId, Arg.Any<CancellationToken>()).Returns([]);

        _documentsService.AddDocumentAsync(shop.TransactionId, FinanceTracker.Contracts.Documents.DocumentKind.Receipt,
                "till.pdf", Arg.Any<Stream>(), Arg.Any<CancellationToken>())
            .Returns(new FinanceTracker.Contracts.Documents.Document
            {
                Id = Guid.NewGuid(),
                TransactionId = shop.TransactionId,
                FileName = "till.pdf",
                ContentType = "application/pdf",
                Size = 2048,
                CanDelete = true
            });

        _transactionsService.GetTransactionAsync(shop.TransactionId, Arg.Any<CancellationToken>())
            .Returns(TransactionListTests.Transaction("Supermarket", -49.99m, id: shop.TransactionId,
                documentCount: 1));

        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        Render<MudSnackbarProvider>();
        IRenderedComponent<YourTransactions> cut = await RenderPageAsync();

        // Act
        await RowMenu.StartAsync(cut, popovers, "Supermarket", "Add a document");
        dialogs.WaitForState(() => dialogs.Markup.Contains("No documents yet.", StringComparison.Ordinal));

        dialogs.FindComponent<Microsoft.AspNetCore.Components.Forms.InputFile>()
            .UploadFiles(InputFileContent.CreateFromText("%PDF-1.7", "till.pdf", contentType: "application/pdf"));

        // Assert
        cut.WaitForState(() => cut.FindAll(".mud-chip").Any(static x => x.TextContent.Trim() == "Receipt"));
        await _transactionsService.Received(1).GetTransactionAsync(shop.TransactionId, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Menu_Pending_DoesntOfferDocuments()
    {
        // Arrange
        Show(TransactionListTests.Transaction("Supermarket", -20m, pending: true));
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<YourTransactions> cut = await RenderPageAsync();

        // Act
        IReadOnlyList<(string Text, bool Disabled)> pending = await RowMenu.ItemsAsync(cut, popovers, "Supermarket");

        // Assert
        await Assert.That(pending.Select(static x => x.Text)).DoesNotContain("Add a document");
    }

    [Test]
    public async Task Menu_SharedReadOnlyWithDocuments_OffersToLookAtThem()
    {
        // Arrange
        Show(TransactionListTests.Transaction("Supermarket", -20m, isReadOnly: true, sharedBy: "Sam Taylor",
            documentCount: 2));

        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<YourTransactions> cut = await RenderPageAsync();

        // Act
        IReadOnlyList<(string Text, bool Disabled)> items = await RowMenu.ItemsAsync(cut, popovers, "Supermarket");

        // Assert
        await Assert.That(items.Select(static x => x.Text)).Contains("Documents (2)");
    }

    [Test]
    public async Task Menu_MoneyIn_DoesntOfferReturnOrWarranty()
    {
        // Arrange
        Show(TransactionListTests.Transaction("Supermarket", 20m));
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<YourTransactions> cut = await RenderPageAsync();

        // Act
        IReadOnlyList<(string Text, bool Disabled)> items = await RowMenu.ItemsAsync(cut, popovers, "Supermarket");

        // Assert
        await Assert.That(items.Select(static x => x.Text)).DoesNotContain("Add return or warranty");
    }

    [Test]
    public async Task Menu_NoOwnTags_DoesNotOfferToRemoveThem()
    {
        // Arrange
        Show(TransactionListTests.Transaction("Supermarket", -100m));
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<YourTransactions> cut = await RenderPageAsync();

        // Act
        IReadOnlyList<(string Text, bool Disabled)> items = await RowMenu.ItemsAsync(cut, popovers, "Supermarket");

        // Assert
        await Assert.That(items.Select(static x => x.Text)).DoesNotContain("Remove tags");
    }

    [Test]
    public async Task AddTags_BeforeAnyAreMade_SaysToMakeSomeFirst()
    {
        // Arrange, no tags yet
        Show(TransactionListTests.Transaction("Supermarket", -100m));
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<MudSnackbarProvider> snackbars = Render<MudSnackbarProvider>();
        IRenderedComponent<YourTransactions> cut = await RenderPageAsync();

        // Act
        await RowMenu.ChooseAsync(cut, popovers, "Supermarket", "Add tags");

        // Assert
        snackbars.WaitForState(() =>
            snackbars.Markup.Contains("You haven't made any tags yet, add some on the Tags page first"));

        await _classificationService.DidNotReceive().AddCustomClassificationsToTransactionAsync(
            Arg.Any<AddCustomClassificationsToTransaction>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task ExportCsv_SavesWhatTheFiltersShowAsAFile()
    {
        // Arrange
        Show(TransactionListTests.Transaction("Supermarket", -100m));
        IRenderedComponent<YourTransactions> cut = await RenderPageAsync();
        cut.Find("input[placeholder='Search descriptions and notes']").Input("Super");

        cut.WaitForState(() =>
            cut.Find("input[placeholder='Search descriptions and notes']").GetAttribute("value") == "Super");

        await cut.FindAll("button").Single(static x => x.TextContent.Trim() == "Apply").ClickAsync(new());
        cut.WaitForState(() => cut.Markup.Contains("Actions for Supermarket"));

        // Act
        await cut.InvokeAsync(() => cut.FindAll("button").Single(static x => x.TextContent.Trim() == "Export CSV")
            .Click());

        // Assert
        cut.WaitForState(() => JSInterop.Invocations.Any(static x => x.Identifier == "ftDownloadFile"));
        JSRuntimeInvocation saved = JSInterop.Invocations.Single(static x => x.Identifier == "ftDownloadFile");

        using (Assert.Multiple())
        {
            await _exportsService.Received(1).WriteTransactionsCsvAsync(
                Arg.Is<FilterTransactions>(x => x.SearchTerm == "Super"), Arg.Any<Stream>(),
                Arg.Any<CancellationToken>());

            await Assert.That(saved.Arguments[0]).IsEqualTo("fintrack-transactions-2026-11-04.csv");
            await Assert.That(saved.Arguments[1]).IsEqualTo("text/csv");
        }
    }

    [Test]
    public async Task ExportCsv_WhenItFails_SaysSo()
    {
        // Arrange
        Show(TransactionListTests.Transaction("Supermarket", -100m));

        _exportsService.WriteTransactionsCsvAsync(Arg.Any<FilterTransactions>(), Arg.Any<Stream>(),
                Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("The server didn't answer"));

        IRenderedComponent<MudSnackbarProvider> snackbars = Render<MudSnackbarProvider>();
        IRenderedComponent<YourTransactions> cut = await RenderPageAsync();

        // Act
        await cut.InvokeAsync(() => cut.FindAll("button").Single(static x => x.TextContent.Trim() == "Export CSV")
            .Click());

        // Assert
        snackbars.WaitForState(() => snackbars.Markup.Contains("Couldn't export your transactions, try again"));
        await Assert.That(JSInterop.Invocations.Any(static x => x.Identifier == "ftDownloadFile")).IsFalse();
    }

    [Test]
    public async Task Synced_RefreshesWithTheSameFiltersAndTheirOptions()
    {
        // Arrange
        Show(TransactionListTests.Transaction("Supermarket", -100m));
        IRenderedComponent<YourTransactions> cut = await RenderPageAsync();
        AngleSharp.Dom.IElement search = cut.Find("input[placeholder='Search descriptions and notes']");
        search.Input("Super");

        cut.WaitForState(() =>
            cut.Find("input[placeholder='Search descriptions and notes']").GetAttribute("value") == "Super");

        await cut.FindAll("button").Single(static x => x.TextContent.Trim() == "Apply").ClickAsync(new());
        cut.WaitForState(() => cut.Markup.Contains("Actions for Supermarket"));

        Show(TransactionListTests.Transaction("Supermarket", -100m),
            TransactionListTests.Transaction("Supermarket petrol", -40m));

        _transactionsService.ClearReceivedCalls();

        // Act
        await cut.InvokeAsync(_applicationState.NotifySyncedAsync);

        // Assert
        cut.WaitForState(() => cut.Markup.Contains("Actions for Supermarket petrol"));

        using (Assert.Multiple())
        {
            await _transactionsService.Received(1).GetTransactionPageAsync(
                Arg.Is<TransactionPageRequest>(x => x.Filter.SearchTerm == "Super"), Arg.Any<CancellationToken>());

            _transactionsService.Received(1).GetAccountsForTransactionFiltersAsync(Arg.Any<CancellationToken>());

            await Assert.That(cut.Find("input[placeholder='Search descriptions and notes']").GetAttribute("value"))
                .IsEqualTo("Super");
        }
    }

    private static string Remaining(IRenderedComponent<MudDialogProvider> dialogs) =>
        dialogs.Find(".ft-split__remaining").TextContent.Trim();

    /// <summary>
    /// Every page the server's asked for has <paramref name="transactions"/>, and that's all that match.
    /// </summary>
    /// <summary>
    /// Opens the Change menu of the bar shown while choosing, and clicks <paramref name="item"/>, without waiting for
    /// what it does.
    /// </summary>
    private static async Task<Task> StartBulkChangeAsync(IRenderedComponent<YourTransactions> cut,
        IRenderedComponent<MudPopoverProvider> popovers, string item)
    {
        // Found and clicked in one go on the renderer, so nothing drawn in between leaves the click with nowhere to go
        await cut.InvokeAsync(() => cut.FindAll(".ft-bulk-bar button")
            .Single(static x => x.TextContent.Trim() == "Change")
            .ClickAsync(new()));

        popovers.WaitForElements(".mud-popover-open .mud-menu-item");

        return popovers.InvokeAsync(() => popovers.FindAll(".mud-popover-open .mud-menu-item")
            .Single(x => x.TextContent.Trim() == item)
            .ClickAsync(new()));
    }

    /// <summary>
    /// Opens the saved views menu, labelled <paramref name="label"/>, and clicks <paramref name="item"/>.
    /// </summary>
    private static async Task ChooseViewAsync(IRenderedComponent<YourTransactions> cut,
        IRenderedComponent<MudPopoverProvider> popovers, string label, string item) =>
        await await StartViewAsync(cut, popovers, label, item);

    /// <summary>
    /// Opens the saved views menu and clicks <paramref name="item"/>, without waiting for what it does.
    /// </summary>
    private static async Task<Task> StartViewAsync(IRenderedComponent<YourTransactions> cut,
        IRenderedComponent<MudPopoverProvider> popovers, string label, string item)
    {
        await cut.FindAll("button").Single(x => x.TextContent.Trim() == label).ClickAsync(new());

        return popovers.WaitForElements(".mud-popover-open .mud-menu-item")
            .Single(x => x.TextContent.Trim().StartsWith(item, StringComparison.Ordinal))
            .ClickAsync(new());
    }

    private void Show(params Transaction[] transactions) =>
        _transactionsService.GetTransactionPageAsync(Arg.Any<TransactionPageRequest>(), Arg.Any<CancellationToken>())
            .Returns(new TransactionPage { Transactions = transactions, TotalCount = transactions.Length });

    /// <summary>
    /// The page in a desktop width window, once the grid's loaded its first page.
    /// </summary>
    private async Task<IRenderedComponent<YourTransactions>> RenderPageAsync()
    {
        IRenderedComponent<YourTransactions> cut =
            Render<YourTransactions>(p => p.AddCascadingValue(_applicationState));

        await ResizeAsync(cut, Breakpoint.Lg, 1280);
        cut.WaitForState(() => cut.Markup.Contains("1 transaction"));
        cut.WaitForElement("[aria-label='Actions for Supermarket']");

        return cut;
    }

    /// <summary>
    /// The window changes to <paramref name="width"/>, at <paramref name="breakpoint"/>, which shows the grid or the
    /// phone list.
    /// </summary>
    private async Task ResizeAsync(IRenderedComponent<YourTransactions> cut, Breakpoint breakpoint, int width)
    {
        BrowserViewportEventArgs resized = new(Guid.NewGuid(), new BrowserWindowSize { Width = width, Height = 800 },
            breakpoint, isImmediate: true);

        foreach (IBrowserViewportObserver observer in _viewportObservers.ToList())
        {
            await cut.InvokeAsync(() => observer.NotifyBrowserViewportChangeAsync(resized));
        }
    }
}
