namespace FinanceTracker.Contracts.NetWorth;

/// <summary>
/// How a projection's chance of reaching a goal reads, the same on the page, in the PDF and to the AI.
/// </summary>
public static class ProjectionOdds
{
    /// <summary>
    /// e.g. <c>About 7 in 10</c>. Never certain either way, as it's only an estimate.
    /// </summary>
    /// <param name="inTen">How many simulated runs in 10 reach it.</param>
    public static string Text(int inTen)
    {
        if (inTen <= 0)
        {
            return "Less than 1 in 10";
        }

        if (inTen >= 10)
        {
            return "More than 9 in 10";
        }

        return $"About {inTen} in 10";
    }
}
