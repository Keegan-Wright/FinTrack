using AngleSharp.Dom;
using Bunit;
using FinanceTracker.Client.Components.Budgets;
using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.Transactions;
using MudBlazor;

namespace FinanceTracker.Tests.Unit.Client.Budgets;

public class OneOffBudgetRowTests : ComponentTestBase
{
    private static readonly Guid Holiday = Guid.NewGuid();
    private static readonly Guid Joint = Guid.NewGuid();
    private static readonly Dictionary<Guid, string> TagNames = new() { [Holiday] = "Holiday" };
    private static readonly DateOnly StartsOn = new(2026, 6, 1);
    private static readonly DateOnly EndsOn = new(2026, 6, 14);

    [Test]
    public async Task Running_ShowsTheDayAndPace()
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        IRenderedComponent<OneOffBudgetRow> cut = RenderRow(Status(OneOffBudgetState.Running, spent: 700m,
            expected: 600m, paidBefore: 400m), StartsOn.AddDays(2));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("1 Jun – 14 Jun · Day 3 of 14");
            await Assert.That(cut.Markup).Contains("£800.00 left");
            await Assert.That(cut.Markup).Contains("£100.00 ahead of pace");
            await Assert.That(cut.Markup).Contains("£400.00 paid before it started");
            await Assert.That(cut.FindAll(".ft-budget__pace")).Count().IsEqualTo(1);
        }
    }

    [Test]
    public async Task Upcoming_SaysWhenItStarts_WithoutAPace()
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        IRenderedComponent<OneOffBudgetRow> cut = RenderRow(Status(OneOffBudgetState.Upcoming, spent: 400m,
            expected: 400m, paidBefore: 400m), StartsOn.AddDays(-12));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Starts in 12 days");
            await Assert.That(cut.Markup).Contains("£400.00 paid ahead");
            await Assert.That(cut.Markup).DoesNotContain("pace");
        }
    }

    [Test]
    [Arguments(1420, "£80.00 under")]
    [Arguments(1500, "On budget")]
    [Arguments(1530, "£30.00 over")]
    public async Task Ended_SaysHowItWent(int spent, string expected)
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        IRenderedComponent<OneOffBudgetRow> cut = RenderRow(Status(OneOffBudgetState.Ended, spent, expected: 1500m),
            EndsOn.AddDays(30));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains(expected);
            await Assert.That(cut.Markup).DoesNotContain("pace");
        }
    }

    [Test]
    public async Task Name_OpensItsTransactions_OnTheDaysItCounts()
    {
        // Arrange
        OneOffBudgetStatus status = Status(OneOffBudgetState.Running, spent: 0m, expected: 0m);

        // Act
        IElement link = RenderRow(status, StartsOn).Find(".ft-budget__name a");

        // Assert
        string address = link.GetAttribute("href")!;
        TransactionFilterLink filters = TransactionFilterLink.Read(address);

        using (Assert.Multiple())
        {
            await Assert.That(address).StartsWith("Transactions#");
            await Assert.That(filters.From).IsEqualTo(status.CountsFrom);
            await Assert.That(filters.To).IsEqualTo(EndsOn);
            await Assert.That(filters.Tags).IsEquivalentTo(["Holiday"]);
            await Assert.That(filters.AccountIds).IsEquivalentTo([Joint]);
        }
    }

    [Test]
    public async Task Name_ItsTagsCantBeNamed_IsNoLink()
    {
        // Act, a link would show everything on the account
        IRenderedComponent<OneOffBudgetRow> cut = Render<OneOffBudgetRow>(p => p
            .Add(x => x.Status, Status(OneOffBudgetState.Running, spent: 0m, expected: 0m))
            .Add(x => x.Budget, Trip())
            .Add(x => x.Today, StartsOn));

        // Assert
        await Assert.That(cut.FindAll(".ft-budget__name a")).IsEmpty();
    }

    [Test]
    public async Task SharedByAnother_CanBeEditedButNotDeleted()
    {
        // Arrange
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();

        IRenderedComponent<OneOffBudgetRow> cut = RenderRow(
            Status(OneOffBudgetState.Running, spent: 0m, expected: 0m, sharedBy: "Jane Doe"), StartsOn);

        // Act
        IReadOnlyList<(string Text, bool Disabled)> items = await RowMenu.ItemsAsync(cut, popovers, "Spain");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(items.Select(static x => x.Text)).IsEquivalentTo(["Edit"]);
            await Assert.That(cut.Markup).Contains("Household · Jane Doe");
        }
    }

    [Test]
    [Arguments(OneOffBudgetState.Upcoming, 183.34, "£400.00 saved in Holiday fund, £183.34 a month needed")]
    [Arguments(OneOffBudgetState.Upcoming, 0, "£400.00 saved in Holiday fund")]
    [Arguments(OneOffBudgetState.Running, 0, "£400.00 saved in Holiday fund")]
    [Arguments(OneOffBudgetState.Ended, 0, null)]
    public async Task SavedFor_SaysWhatsSavedAndStillNeeded(OneOffBudgetState state, decimal setAside,
        string? expected)
    {
        // Arrange
        using CultureScope culture = new();
        OneOffBudgetStatus status = new()
        {
            Name = "Trip to Spain", State = state, SavingsGoalName = "Holiday fund", Saved = 400m,
            SetAsidePerMonth = setAside
        };

        // Act, Assert
        await Assert.That(OneOffBudgetText.SavedFor(status)).IsEqualTo(expected);
    }

    private IRenderedComponent<OneOffBudgetRow> RenderRow(OneOffBudgetStatus status, DateOnly today) =>
        Render<OneOffBudgetRow>(p => p
            .Add(x => x.Status, status)
            .Add(x => x.Budget, Trip())
            .Add(x => x.TagNames, TagNames)
            .Add(x => x.Today, today));

    private static Budget Trip() => new()
    {
        Id = Guid.NewGuid(),
        Name = "Spain",
        TagIds = [Holiday],
        AccountIds = [Joint],
        AccountNames = new Dictionary<Guid, string> { [Joint] = "Joint" }
    };

    private static OneOffBudgetStatus Status(OneOffBudgetState state, decimal spent, decimal expected,
        decimal paidBefore = 0m, string? sharedBy = null) => new()
    {
        BudgetId = Guid.NewGuid(),
        Name = "Spain",
        State = state,
        StartsOn = StartsOn,
        EndsOn = EndsOn,
        CountsFrom = StartsOn.AddDays(-60),
        Total = 1500m,
        Spent = spent,
        PaidBefore = paidBefore,
        Remaining = 1500m - spent,
        ExpectedByNow = expected,
        OnPace = spent <= expected,
        SharedBy = sharedBy,
        IsHousehold = sharedBy is not null
    };
}
