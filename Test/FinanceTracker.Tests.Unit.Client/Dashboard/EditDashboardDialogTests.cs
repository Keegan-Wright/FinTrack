using Bunit;
using FinanceTracker.Client.Components.Dashboard;
using FinanceTracker.Contracts.Dashboard;
using FinanceTracker.Contracts.SavedViews;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using TUnit.Assertions.Enums;

namespace FinanceTracker.Tests.Unit.Client.Dashboard;

/// <summary>
/// The dashboard editor, moving cards with their arrows or by dropping them, and putting them back as usual.
/// </summary>
public class EditDashboardDialogTests : ComponentTestBase
{
    private IRenderedComponent<MudDialogProvider> _dialogs = null!;
    private IDialogReference _dialog = null!;

    [Test]
    public async Task ArrowUp_MovesTheCardAPlaceEarlier()
    {
        // Arrange
        await OpenAsync(DashboardArrangement.Default);

        // Act
        _dialogs.Find("button[aria-label='Move Health up']").Click();
        DashboardEdit edit = await SaveAsync();

        // Assert
        await Assert.That(edit.Arrangement.Order.Take(3)).IsEquivalentTo(
            [DashboardCard.Summary, DashboardCard.Health, DashboardCard.SafeToSpend], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Arrows_AtEachEnd_AreOff()
    {
        // Arrange
        await OpenAsync(DashboardArrangement.Default);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_dialogs.Find("button[aria-label='Move Summary up']").HasAttribute("disabled")).IsTrue();

            await Assert.That(_dialogs.Find("button[aria-label='Move Savings goals down']").HasAttribute("disabled"))
                .IsTrue();
        }
    }

    [Test]
    public async Task Dropped_GoesWhereItWasDropped()
    {
        // Arrange
        await OpenAsync(DashboardArrangement.Default);
        IRenderedComponent<EditDashboardDialog> editor = _dialogs.FindComponent<EditDashboardDialog>();

        // Act
        await editor.InvokeAsync(() =>
            editor.Instance.OnDropped(new MudItemDropInfo<DashboardCard>(DashboardCard.Budgets, "dashboard-cards", 0)));

        DashboardEdit edit = await SaveAsync();

        // Assert
        await Assert.That(edit.Arrangement.Order[0]).IsEqualTo(DashboardCard.Budgets);
    }

    [Test]
    public async Task Reset_PutsEveryCardBackAsUsual()
    {
        // Arrange
        DashboardArrangement arranged = DashboardArrangement.From(new DashboardCards
        {
            Order = [DashboardCard.Budgets], Hidden = [DashboardCard.Budgets]
        });

        await OpenAsync(arranged);

        // Act
        _dialogs.Find("button.mr-auto").Click();
        DashboardEdit edit = await SaveAsync();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(edit.Arrangement.IsDefault).IsTrue();
            await Assert.That(arranged.IsDefault).IsFalse();
        }
    }

    [Test]
    public async Task Reset_AlreadyAsUsual_IsOff()
    {
        // Arrange
        await OpenAsync(DashboardArrangement.Default);

        // Assert
        await Assert.That(_dialogs.Find("button.mr-auto").HasAttribute("disabled")).IsTrue();
    }

    [Test]
    public async Task SavedViews_None_NotOffered()
    {
        // Arrange
        await OpenAsync(DashboardArrangement.Default);

        // Assert
        await Assert.That(_dialogs.Markup).DoesNotContain("Saved views");
    }

    [Test]
    public async Task ViewSwitchedBack_IsntCountedAsAChange()
    {
        // Arrange
        Guid viewId = Guid.NewGuid();

        await OpenAsync(DashboardArrangement.Default,
            [new SavedView { Id = viewId, Name = "Joint bills", Link = "#tag=Bills", IsPinned = true }]);

        // Act
        _dialogs.Find("input[aria-label='Pin Joint bills']").Change(false);
        _dialogs.Find("input[aria-label='Pin Joint bills']").Change(true);
        DashboardEdit edit = await SaveAsync();

        // Assert
        await Assert.That(edit.Pins).IsEmpty();
    }

    private async Task OpenAsync(DashboardArrangement arrangement, List<SavedView>? views = null)
    {
        _dialogs = Render<MudDialogProvider>();
        DialogParameters<EditDashboardDialog> parameters = new()
        {
            { x => x.Arrangement, arrangement },
            { x => x.SavedViews, views ?? [] }
        };

        _dialog = await _dialogs.InvokeAsync(() => Services.GetRequiredService<IDialogService>()
            .ShowAsync<EditDashboardDialog>("Edit dashboard", parameters));

        _dialogs.WaitForElement(".ft-dashboard-editor");
    }

    private async Task<DashboardEdit> SaveAsync()
    {
        _dialogs.FindAll("button").Single(static x => x.TextContent.Trim() == "Save").Click();
        DialogResult? result = await _dialog.Result.WaitAsync(TestTimeouts.Wait);

        return (DashboardEdit)result!.Data!;
    }
}
