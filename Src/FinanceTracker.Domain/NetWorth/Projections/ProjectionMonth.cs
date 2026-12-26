namespace FinanceTracker.Domain.NetWorth.Projections;

/// <summary>
/// What happens in a month whichever way growth goes, so it's worked out once for every run. Amounts are in the
/// month's own money.
/// </summary>
/// <param name="Prices">How many times today's prices the month's are, e.g. 1.02 after a year at 2%.</param>
/// <param name="IntoAssets">How many times today's amounts what's added to assets is, 1 when it stays level.</param>
/// <param name="IntoCash">What goes into cash, saving and paid off debts' payments.</param>
/// <param name="Owed">What's owed on every debt at the end of it.</param>
/// <param name="OwedOnHome">What's owed on the home's mortgages at the end of it.</param>
/// <param name="Withdrawals">What's taken out in it.</param>
internal sealed record ProjectionMonth(double Prices, double IntoAssets, double IntoCash, double Owed,
    double OwedOnHome, IReadOnlyList<ProjectionWithdrawal> Withdrawals);
