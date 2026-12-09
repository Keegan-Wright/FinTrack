using Bunit;
using FinanceTracker.Client;
using FinanceTracker.Client.Common;
using FinanceTracker.Contracts.Bills;
using FinanceTracker.Contracts.Classifications;
using FinanceTracker.Contracts.Debts;
using FinanceTracker.Contracts.HouseholdMember;
using FinanceTracker.Contracts.Rules;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using RulesPage = FinanceTracker.Client.Pages.Rules;

namespace FinanceTracker.Tests.Unit.Client.Rules;

public class RulesPageTests : ComponentTestBase
{
    private readonly IAssetsService _assetsService = Substitute.For<IAssetsService>();
    private readonly List<FinanceTracker.Contracts.Assets.Asset> _assets = [];

    private readonly IRulesService _rulesService = Substitute.For<IRulesService>();
    private readonly ITransactionsService _transactionsService = Substitute.For<ITransactionsService>();
    private readonly ApplicationState _applicationState = new();
    private readonly List<Rule> _rules = [Rule("First"), Rule("Second")];

    public RulesPageTests()
    {
        AddBunitPersistentComponentState();
        _transactionsService.GetAccountsForTransactionFiltersAsync(Arg.Any<CancellationToken>())
            .Returns(AsyncEnumerable.Empty<TransactionAccountFilter>());
        IClassificationService classificationService = Substitute.For<IClassificationService>();
        classificationService.GetAllCustomClassificationsAsync(Arg.Any<CancellationToken>())
            .Returns(AsyncEnumerable.Empty<Classification>());

        Services.AddSingleton(_rulesService);
        Services.AddSingleton(_transactionsService);
        Services.AddSingleton(classificationService);
        IBillsService billsService = Substitute.For<IBillsService>();
        billsService.GetBillsAsync(Arg.Any<CancellationToken>()).Returns(AsyncEnumerable.Empty<Bill>());
        IDebtsService debtsService = Substitute.For<IDebtsService>();
        debtsService.GetDebtsAsync(Arg.Any<CancellationToken>()).Returns(AsyncEnumerable.Empty<Debt>());
        Services.AddSingleton(billsService);
        Services.AddSingleton(debtsService);
        _assetsService.GetAssetsAsync(Arg.Any<CancellationToken>())
            .Returns(_ => _assets.ToAsyncEnumerable());
        Services.AddSingleton(_assetsService);
        IHouseholdMemberService householdMemberService = Substitute.For<IHouseholdMemberService>();
        householdMemberService.GetHouseholdMembersAsync(Arg.Any<CancellationToken>())
            .Returns(AsyncEnumerable.Empty<HouseholdMember>());
        Services.AddSingleton(householdMemberService);

        _rulesService.GetRulesAsync(Arg.Any<CancellationToken>()).Returns(_ => _rules.ToAsyncEnumerable());
    }

    [Test]
    public async Task SharedRules_ListedApart_OnlyThoseTheyCanChangeOpen_AndReorderingLeavesThemOut()
    {
        // Arrange
        Guid samsTag = Guid.NewGuid();
        Rule canChange = Shared("Sam's shops", canChange: true, samsTag);
        Rule canSee = Shared("Sam's savings", canChange: false, samsTag);
        _rules.AddRange([canChange, canSee]);
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<RulesPage> cut = RenderPage();

        // Act
        await RowMenu.ChooseAsync(cut, popovers, "Second", "Move up");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(Names(cut)).IsEquivalentTo(["Second", "First"],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);
            await Assert.That(cut.Markup).Contains("Shared with you");
            await Assert.That(cut.Markup).Contains("Sam Taylor's · you can change it");
            await Assert.That(cut.Markup).Contains("Sam Taylor's · you can see it");
            await Assert.That(cut.Markup).Contains("Groceries");
            await Assert.That(cut.FindAll($"a[href='Rules/{canChange.Id}']")).IsNotEmpty();
            await Assert.That(cut.FindAll($"a[href='Rules/{canSee.Id}']")).IsEmpty();
            await _rulesService.Received(1).ReorderRulesAsync(
                Arg.Is<ReorderRules>(x => x.RuleIds.SequenceEqual(new[] { _rules[1].Id, _rules[0].Id })),
                Arg.Any<CancellationToken>());
        }
    }

    [Test]
    public async Task Reorder_Saves_TheRulesInTheirNewOrder()
    {
        // Arrange
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<RulesPage> cut = RenderPage();

        // Act
        await RowMenu.ChooseAsync(cut, popovers, "Second", "Move up");

        // Assert
        using (Assert.Multiple())
        {
            await _rulesService.Received(1).ReorderRulesAsync(
                Arg.Is<ReorderRules>(x => x.RuleIds.SequenceEqual(new[] { _rules[1].Id, _rules[0].Id })),
                Arg.Any<CancellationToken>());
            await Assert.That(Names(cut)).IsEquivalentTo(["Second", "First"],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);
        }
    }

    [Test]
    public async Task Reorder_ThatCantBeSaved_PutsTheOrderBack()
    {
        // Arrange
        _rulesService.ReorderRulesAsync(Arg.Any<ReorderRules>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("offline"));
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<RulesPage> cut = RenderPage();

        // Act
        await RowMenu.ChooseAsync(cut, popovers, "Second", "Move up");

        // Assert
        await Assert.That(Names(cut)).IsEquivalentTo(["First", "Second"],
            TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task Delete_Confirmed_DeletesTheRuleAndTakesItOffTheList()
    {
        // Arrange
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<RulesPage> cut = RenderPage();

        // Act
        Task choosing = await RowMenu.StartAsync(cut, popovers, "First", "Delete");
        await RowMenu.ConfirmAsync(dialogs, "Delete");
        await choosing;

        // Assert
        using (Assert.Multiple())
        {
            await _rulesService.Received(1).DeleteRuleAsync(_rules[0].Id, Arg.Any<CancellationToken>());
            await Assert.That(Names(cut)).IsEquivalentTo(["Second"]);
        }
    }

    [Test]
    public async Task Delete_Cancelled_KeepsTheRule()
    {
        // Arrange
        IRenderedComponent<MudDialogProvider> dialogs = Render<MudDialogProvider>();
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();
        IRenderedComponent<RulesPage> cut = RenderPage();

        // Act
        Task choosing = await RowMenu.StartAsync(cut, popovers, "First", "Delete");
        await RowMenu.ConfirmAsync(dialogs, "Cancel");
        await choosing;

        // Assert
        await _rulesService.DidNotReceive().DeleteRuleAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Switch_TurnsTheRuleOffKeepingEverythingElse()
    {
        // Arrange
        Rule off = Rule("First", enabled: false);
        _rulesService.UpdateRuleAsync(_rules[0].Id, Arg.Any<SaveRule>(), Arg.Any<CancellationToken>()).Returns(off);
        IRenderedComponent<RulesPage> cut = RenderPage();

        // Act
        cut.FindAll("input[type=checkbox]")[0].Change(false);

        // Assert
        using (Assert.Multiple())
        {
            await _rulesService.Received(1).UpdateRuleAsync(_rules[0].Id,
                Arg.Is<SaveRule>(x => !x.IsEnabled && x.Name == "First" && x.Conditions.Count == 1),
                Arg.Any<CancellationToken>());
            await Assert.That(cut.FindAll("input[type=checkbox]")[0].HasAttribute("checked")).IsFalse();
        }
    }

    [Test]
    public async Task NoRules_SaysHowToStart()
    {
        // Arrange
        _rules.Clear();

        // Act
        IRenderedComponent<RulesPage> cut = RenderPage();

        // Assert
        await Assert.That(cut.Markup).Contains("No rules yet");
    }

    [Test]
    public async Task Synced_RefreshesTheAccountsButKeepsTheRules()
    {
        // Arrange
        IRenderedComponent<RulesPage> cut = RenderPage();

        // Act
        await cut.InvokeAsync(_applicationState.NotifySyncedAsync);

        // Assert
        using (Assert.Multiple())
        {
            _transactionsService.Received(2).GetAccountsForTransactionFiltersAsync(Arg.Any<CancellationToken>());
            _rulesService.Received(1).GetRulesAsync(Arg.Any<CancellationToken>());
            await Assert.That(Names(cut)).IsEquivalentTo(["First", "Second"],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);
        }
    }

    private IRenderedComponent<RulesPage> RenderPage() =>
        Render<RulesPage>(p => p.AddCascadingValue(_applicationState));

    private static IEnumerable<string> Names(IRenderedComponent<RulesPage> cut) =>
        cut.FindAll(".ft-rule__name").Select(static x => x.TextContent);

    private static Rule Shared(string name, bool canChange, Guid tagId) => new()
    {
        Id = Guid.NewGuid(),
        Name = name,
        IsEnabled = true,
        Conditions =
        [
            new RuleCondition
            {
                Field = RuleField.Description, Operator = RuleOperator.Contains,
                Value = "SHOP"
            }
        ],
        Actions = [new RuleAction { Type = RuleActionType.AddTag, ClassificationId = tagId }],
        SharedBy = "Sam Taylor",
        CanChange = canChange,
        Names = new Dictionary<Guid, string> { [tagId] = "Groceries" }
    };

    private static Rule Rule(string name, bool enabled = true) => new()
    {
        Id = Guid.NewGuid(),
        Name = name,
        IsEnabled = enabled,
        Conditions =
        [
            new RuleCondition
            {
                Field = RuleField.Description, Operator = RuleOperator.Contains,
                Value = name.ToUpperInvariant()
            }
        ],
        Actions = [new RuleAction { Type = RuleActionType.MarkNotATransfer }]
    };
}
