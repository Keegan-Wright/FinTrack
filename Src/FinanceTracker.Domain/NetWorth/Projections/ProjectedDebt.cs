namespace FinanceTracker.Domain.NetWorth.Projections;

/// <summary>
/// A debt as a projection starts with it.
/// </summary>
/// <param name="Name">Its name, for when it's paid off.</param>
/// <param name="Owed">What's owed today.</param>
/// <param name="InterestRate">The yearly rate (APR) as a percentage.</param>
/// <param name="MonthlyPayment">What's paid each month, 0 when the user hasn't said.</param>
/// <param name="IsOnHome">Whether it's a mortgage on a home, left out of the figure without the home.</param>
public sealed record ProjectedDebt(string Name, decimal Owed, decimal InterestRate, decimal MonthlyPayment,
    bool IsOnHome)
{
    /// <summary>
    /// Whether it has no monthly payment, so it's kept level. A saved debt always has one.
    /// </summary>
    public bool StaysLevel => MonthlyPayment <= 0;
}
