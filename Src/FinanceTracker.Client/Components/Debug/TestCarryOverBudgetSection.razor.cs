using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Budgets;
using MudBlazor;

namespace FinanceTracker.Client.Components.Debug;

/// <summary>
/// The test carry-over budget added and removed on the Debug page, see <see cref="TestCarryOverBudget"/>.
/// </summary>
public sealed partial class TestCarryOverBudgetSection
{
    private List<Budget>? _budgets;

    /// <summary>
    /// The user's own test budgets there are now.
    /// </summary>
    private List<Budget> TestBudgets =>
        _budgets?.Where(static x => x.Name == TestCarryOverBudget.Name && x.SharedBy is null).ToList() ?? [];

    /// <summary>
    /// How many test budgets there are, or that the budgets are still loading.
    /// </summary>
    private string StateText
    {
        get
        {
            if (_budgets is null)
            {
                return "Loading your budgets.";
            }

            int count = TestBudgets.Count;

            if (count == 0)
            {
                return "No test budget yet.";
            }

            return count == 1 ? "1 test budget." : $"{count} test budgets.";
        }
    }

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync();
        await LoadAsync();
    }

    /// <summary>
    /// Adds the test budget, then shows how many there are.
    /// </summary>
    private async Task AddAsync()
    {
        ApplicationState.ShowLoading("Adding the test budget");

        try
        {
            await BudgetsService.AddTestCarryOverBudgetAsync(ComponentCancellation);
            Snackbar.Add("Test budget added", Severity.Success);
        }
        catch (RuleBrokenException exception)
        {
            Snackbar.Add(exception.Message, Severity.Warning);
        }
        catch (Exception) when (!ComponentCancellation.IsCancellationRequested)
        {
            Snackbar.Add("Couldn't add the test budget, try again", Severity.Error);
        }
        finally
        {
            ApplicationState.HideLoading();
        }

        await LoadAsync();
    }

    /// <summary>
    /// Deletes the test budgets once the user says so.
    /// </summary>
    private async Task RemoveAsync()
    {
        bool? confirmed = await DialogService.ShowMessageBoxAsync("Remove the test budgets?",
            "Each one goes, with any money you've moved to or from them.", yesText: "Remove",
            cancelText: "Cancel");

        if (confirmed != true)
        {
            return;
        }

        ApplicationState.ShowLoading("Removing the test budgets");

        try
        {
            foreach (Budget budget in TestBudgets)
            {
                await BudgetsService.DeleteBudgetAsync(budget.Id, ComponentCancellation);
            }

            Snackbar.Add("Test budgets removed", Severity.Success);
        }
        catch (Exception) when (!ComponentCancellation.IsCancellationRequested)
        {
            Snackbar.Add("Couldn't remove all the test budgets, try again", Severity.Error);
        }
        finally
        {
            ApplicationState.HideLoading();
        }

        await LoadAsync();
    }

    /// <summary>
    /// Loads the user's budgets, to find the test ones among.
    /// </summary>
    private async Task LoadAsync()
    {
        try
        {
            _budgets = await BudgetsService.GetBudgetsAsync(ComponentCancellation).ToListAsync(ComponentCancellation);
        }
        catch (Exception) when (!ComponentCancellation.IsCancellationRequested)
        {
            Snackbar.Add("Couldn't load your budgets, reload the page to see them", Severity.Warning);
        }
    }
}
