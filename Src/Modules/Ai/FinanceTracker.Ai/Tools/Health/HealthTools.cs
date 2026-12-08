using System.ComponentModel;
using System.Globalization;
using FinanceTracker.Contracts.Health;
using FinanceTracker.Contracts.Services;

namespace FinanceTracker.Ai.Tools.Health;

/// <summary>
/// Tools for the health figures on the dashboard.
/// </summary>
/// <param name="healthService">Works out the figures, the same as the dashboard.</param>
/// <param name="pageLinks">Makes the links to the pages its results can be checked on.</param>
public sealed class HealthTools(IHealthService healthService, PageLinks pageLinks)
{
    /// <summary>
    /// The health figures for each of the last finished months, and today's runway.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>The figures.</returns>
    [AiTool("get_health")]
    [Description("Gives the dashboard's health figures for each of the last 12 finished months, newest first: " +
        "savings rate, runway (how many months easy access money would last), bills as a share of spending and " +
        "debt payments as a share of money in, with today's runway and any pointers. Use it for questions like how " +
        "the user is doing, or how much they save. Months run from payday to payday once FinTrack knows the pay.")]
    public async Task<HealthSummary> GetHealthAsync(CancellationToken cancellationToken = default)
    {
        HealthFigures figures = await healthService.GetHealthAsync(cancellationToken);
        List<HealthMonthFound> months = figures.Months
            .Reverse()
            .Select(static x => new HealthMonthFound(
                new DateOnly(x.Year, x.MonthNumber, 1).ToString("yyyy-MM", CultureInfo.InvariantCulture), x.Start,
                x.End, x.MoneyIn, x.Saved, x.SavingsRate, x.EasyAccess, x.SpendingAverage, x.Runway, x.Fixed,
                x.Flexible, x.FixedShare, x.DebtPaid, x.DebtToIncome))
            .ToList();

        return new HealthSummary(figures.EasyAccessNow, figures.RunwayNow, figures.RunwayByNeeds, months,
            [.. figures.Pointers], pageLinks.For(ToolLinks.Dashboard))
        {
            Note = months.Count == 0 ? "There are no finished months yet, so there are no health figures." : null
        };
    }
}
