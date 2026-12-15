using System.ComponentModel;

namespace FinanceTracker.Contracts.Health;

/// <summary>
/// A month's health figures. Amounts spent and paid are positive. A share is null when there was nothing to take it
/// of.
/// </summary>
public class HealthMonth
{
    /// <summary>
    /// The year it's named in.
    /// </summary>
    [Description("The year the month is named in")]
    public required int Year { get; init; }

    /// <summary>
    /// The month it's named after, 1 to 12.
    /// </summary>
    [Description("The month, 1 to 12")]
    public required int MonthNumber { get; init; }

    /// <summary>
    /// Its first day, the payday it starts on when months run from pay to pay.
    /// </summary>
    [Description("The month's first day")]
    public required DateOnly Start { get; init; }

    /// <summary>
    /// Its last day, the day before the next payday when months run from pay to pay.
    /// </summary>
    [Description("The month's last day")]
    public required DateOnly End { get; init; }

    /// <summary>
    /// Money in, transfers left out.
    /// </summary>
    [Description("Money in, transfers left out")]
    public decimal MoneyIn { get; init; }

    /// <summary>
    /// What the rates are taken of. <see cref="MoneyIn"/>, or the household's monthly income when that's more, as pay
    /// can go into accounts the user doesn't see.
    /// </summary>
    [Description("What rates are taken of, money in or the household's monthly income when that's more")]
    public decimal Income { get; init; }

    /// <summary>
    /// Money moved into savings, less money taken back out, and put into goals tracking tags outside savings
    /// accounts. Less than 0 when more came out.
    /// </summary>
    [Description("Money moved into savings, less money taken out")]
    public decimal Saved { get; init; }

    /// <summary>
    /// <see cref="Saved"/> as a whole percentage of <see cref="Income"/>.
    /// </summary>
    [Description("Saved as a percentage of income")]
    public int? SavingsRate { get; init; }

    /// <summary>
    /// What could be got at at the month's end, every account that isn't a card.
    /// </summary>
    [Description("Easy access money at the month's end")]
    public decimal EasyAccess { get; init; }

    /// <summary>
    /// The average of needs, or of all spending when no tags are grouped, over the month and the 2 before.
    /// </summary>
    [Description("The average of needs or spending over the month and the 2 before")]
    public decimal SpendingAverage { get; init; }

    /// <summary>
    /// How many months <see cref="EasyAccess"/> would last at <see cref="SpendingAverage"/>, to one decimal place.
    /// </summary>
    [Description("How many months easy access money would last")]
    public decimal? Runway { get; init; }

    /// <summary>
    /// Spending on bills.
    /// </summary>
    [Description("Spending on bills")]
    public decimal Fixed { get; init; }

    /// <summary>
    /// All other spending.
    /// </summary>
    [Description("All other spending")]
    public decimal Flexible { get; init; }

    /// <summary>
    /// <see cref="Fixed"/> as a whole percentage of all spending.
    /// </summary>
    [Description("Bills as a percentage of all spending")]
    public int? FixedShare { get; init; }

    /// <summary>
    /// Paid towards debts.
    /// </summary>
    [Description("Paid towards debts")]
    public decimal DebtPaid { get; init; }

    /// <summary>
    /// <see cref="DebtPaid"/> as a whole percentage of <see cref="Income"/>.
    /// </summary>
    [Description("Debt payments as a percentage of income")]
    public int? DebtToIncome { get; init; }

    /// <summary>
    /// <see cref="Fixed"/> as a whole percentage of <see cref="Income"/>.
    /// </summary>
    [Description("Bills as a percentage of income")]
    public int? BillsToIncome { get; init; }
}
