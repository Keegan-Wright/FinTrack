using Bunit;
using FinanceTracker.Client.Components.Budgets;
using FinanceTracker.Contracts.Budgets;
using MudBlazor;

namespace FinanceTracker.Tests.Unit.Client.Budgets;

public class BudgetRowTests : ComponentTestBase
{
    [Test]
    public async Task Render_ThisMonth_ShowsThePaceAndCanBeEdited()
    {
        // Arrange
        using CultureScope culture = new();
        bool edited = false;
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();

        // Act
        IRenderedComponent<BudgetRow> cut = Render<BudgetRow>(p => p
            .Add(x => x.Status, Status(spent: 160m, expected: 120m, pending: 12m))
            .Add(x => x.ShowPace, true)
            .Add(x => x.Editable, true)
            .Add(x => x.OnEdit, () => edited = true));

        await RowMenu.ChooseAsync(cut, popovers, "Groceries", "Edit");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("£240.00 left");
            await Assert.That(cut.Markup).Contains("£40.00 ahead of pace");
            await Assert.That(cut.Markup).Contains("£12.00 still pending");
            await Assert.That(cut.FindAll(".ft-budget__pace")).Count().IsEqualTo(1);
            await Assert.That(edited).IsTrue();
        }
    }

    [Test]
    public async Task Render_GoingOver_SaysWhatItsOnPaceForInsteadOfThePace()
    {
        // Arrange
        using CultureScope culture = new();
        BudgetStatus status = new()
        {
            Name = "Groceries",
            Limit = 400m,
            Available = 400m,
            Spent = 300m,
            Remaining = 100m,
            ExpectedByNow = 200m,
            OnPaceFor = 450m,
            GoingOver = true
        };

        // Act
        IRenderedComponent<BudgetRow> cut = Render<BudgetRow>(p => p
            .Add(x => x.Status, status)
            .Add(x => x.ShowPace, true));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("On pace for £450.00");
            await Assert.That(cut.Markup).DoesNotContain("ahead of pace");
        }
    }

    [Test]
    public async Task Render_PastMonth_HasNoPaceOrButtons()
    {
        // Act
        IRenderedComponent<BudgetRow> cut = Render<BudgetRow>(p => p
            .Add(x => x.Status, Status(spent: 430m, expected: 400m)));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.FindAll(".ft-budget__pace")).IsEmpty();
            await Assert.That(cut.FindAll("button")).IsEmpty();
            await Assert.That(cut.Markup).DoesNotContain("pace");
        }
    }

    [Test]
    public async Task Render_TagsDeleted_SaysToChooseOne()
    {
        // Arrange
        BudgetStatus status = Status(spent: 0m, expected: 0m, coversNothing: true);

        // Act
        IRenderedComponent<BudgetRow> cut = Render<BudgetRow>(p => p.Add(x => x.Status, status));

        // Assert
        await Assert.That(cut.Markup).Contains("Its tags were deleted, edit it to choose a tag or account");
    }

    [Test]
    public async Task Render_WithItsBudget_SaysWhatItCovers()
    {
        // Arrange
        Guid groceries = Guid.NewGuid();
        Guid joint = Guid.NewGuid();
        Budget budget = new()
        {
            Id = Guid.NewGuid(), Name = "Groceries", TagIds = [groceries], AccountIds = [joint],
            AccountNames = new Dictionary<Guid, string> { [joint] = "Joint" }
        };

        // Act
        IRenderedComponent<BudgetRow> cut = Render<BudgetRow>(p => p
            .Add(x => x.Status, Status(spent: 0m, expected: 0m))
            .Add(x => x.Budget, budget)
            .Add(x => x.TagNames, new Dictionary<Guid, string> { [groceries] = "Groceries" }));

        // Assert
        await Assert.That(cut.Find(".ft-budget__covers").TextContent).IsEqualTo("Groceries on Joint");
    }

    [Test]
    public async Task Render_AnAccountGone_SaysToChooseAnother()
    {
        // Arrange
        Guid joint = Guid.NewGuid();
        Budget budget = new()
        {
            Id = Guid.NewGuid(), Name = "Joint account", AccountIds = [joint, Guid.NewGuid()],
            AccountNames = new Dictionary<Guid, string> { [joint] = "Joint" }
        };

        // Act
        IRenderedComponent<BudgetRow> cut = Render<BudgetRow>(p => p
            .Add(x => x.Status, Status(spent: 0m, expected: 0m))
            .Add(x => x.Budget, budget));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Find(".ft-budget__covers").TextContent).IsEqualTo("All spending on Joint");
            await Assert.That(cut.Markup).Contains("An account it covers was removed or isn't shared any more");
        }
    }

    [Test]
    public async Task Render_BarSaysWhatItShows()
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        IRenderedComponent<BudgetRow> cut = Render<BudgetRow>(p => p.Add(x => x.Status, Status(120m, 0m)));

        // Assert
        await Assert.That(cut.Find("[aria-label='Groceries, £120.00 of £400.00 spent']")).IsNotNull();
    }

    private static BudgetStatus Status(decimal spent, decimal expected, decimal pending = 0,
        bool coversNothing = false) => new()
    {
        CoversNothing = coversNothing,
        BudgetId = Guid.NewGuid(),
        Name = "Groceries",
        Limit = 400m,
        Available = 400m,
        Spent = spent,
        Pending = pending,
        Remaining = 400m - spent,
        ExpectedByNow = expected,
        OnPace = spent <= expected
    };
}
