using System.ComponentModel;
using FinanceTracker.Contracts.Renewals;
using FinanceTracker.Contracts.Services;

namespace FinanceTracker.Ai.Tools.Renewals;

/// <summary>
/// Tools for what the user renews by a date, e.g. insurance or a passport.
/// </summary>
/// <param name="renewalsService">Reads the renewals, the same as the renewals page.</param>
/// <param name="timeProvider">The clock, whose time zone today is in.</param>
/// <param name="pageLinks">Makes the links to the pages its results can be checked on.</param>
public sealed class RenewalTools(IRenewalsService renewalsService, TimeProvider timeProvider, PageLinks pageLinks)
{
    /// <summary>
    /// Goes with every result with renewals in it. References are left out, as they're kept private.
    /// </summary>
    private const string Basis =
        "Due is when each ends or needs renewing. Once renewed, the user presses Renewed and it moves on by its " +
        "months. Policy numbers aren't given, they're on the renewals page.";

    /// <summary>
    /// Everything the user renews by a date, soonest due first.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    [AiTool("get_renewals")]
    [Description("Insurance, MOTs, passports and the like, with when each is due.")]
    public async Task<object> GetRenewalsAsync(CancellationToken cancellationToken = default)
    {
        List<Renewal> renewals = await renewalsService.GetRenewalsAsync(cancellationToken);
        DateOnly today = LocalDay.Of(timeProvider, timeProvider.GetUtcNow().UtcDateTime);

        List<RenewalSummary> summaries = renewals
            .OrderBy(static x => x.RenewsOn)
            .Select(x => Summary(x, today))
            .ToList();

        return new RenewalList(summaries, pageLinks.For(ToolLinks.Renewals))
        {
            Note = renewals.Count == 0 ? ToolText.NoneKept("renewals") : Basis
        };
    }

    /// <summary>
    /// One renewal in brief.
    /// </summary>
    /// <param name="renewal">The renewal.</param>
    /// <param name="today">Today where the user is.</param>
    private static RenewalSummary Summary(Renewal renewal, DateOnly today)
    {
        DateOnly? lastRenewed = null;

        if (renewal.History.Count > 0)
        {
            lastRenewed = renewal.History[0].RenewedOn;
        }

        return new RenewalSummary(renewal.Name, renewal.Kind, renewal.Provider, renewal.RenewsOn,
            renewal.RenewsOn.DayNumber - today.DayNumber, renewal.RenewEveryMonths, renewal.BillName,
            renewal.AssetName, lastRenewed, renewal.DocumentCount, renewal.SharedBy);
    }
}
