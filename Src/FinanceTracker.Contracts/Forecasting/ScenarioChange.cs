using System.ComponentModel;
using FinanceTracker.Contracts.Bills;

namespace FinanceTracker.Contracts.Forecasting;

/// <summary>
/// One change tried in a what if, never made to anything real. Validate it with
/// <see cref="Validation.ScenarioChangeValidator"/>.
/// </summary>
public class ScenarioChange
{
    /// <summary>
    /// What it tries.
    /// </summary>
    [Description("What the change tries")]
    public ScenarioChangeKind Kind { get; set; } = ScenarioChangeKind.OneOffSpend;

    /// <summary>
    /// The bill, standing order, direct debit, savings goal or debt it's for, null for other kinds.
    /// </summary>
    [Description("The bill, savings goal or debt the change is for, empty for other kinds")]
    public Guid? TargetId { get; set; }

    /// <summary>
    /// The new pay for <see cref="ScenarioChangeKind.ChangePay"/>, the amount more each month for a goal or debt,
    /// what's spent for <see cref="ScenarioChangeKind.OneOffSpend"/>, each payment of a new bill, or what's borrowed
    /// for <see cref="ScenarioChangeKind.TakeLoan"/>. Nothing for <see cref="ScenarioChangeKind.CancelBill"/>.
    /// </summary>
    [Description("The new pay, the amount more each month, a one-off spend, a new bill's payment or what's borrowed")]
    public decimal Amount { get; set; }

    /// <summary>
    /// The day pay changes from, the one-off spend is, a new bill is first paid or a loan arrives, null for other
    /// kinds.
    /// </summary>
    [Description("The day pay changes from, a one-off spend is, a new bill is first paid or a loan arrives")]
    public DateOnly? On { get; set; }

    /// <summary>
    /// What a one-off spend is, or the name of the bill, goal or debt chosen, kept so a change whose one has gone can
    /// still say what it was.
    /// </summary>
    [Description("What a one-off spend is, or the name of the bill, goal or debt chosen")]
    public string? Name { get; set; }

    /// <summary>
    /// How often a new bill is paid, null for other kinds.
    /// </summary>
    [Description("How often a new bill is paid")]
    public BillFrequency? Frequency { get; set; }

    /// <summary>
    /// What a loan repays each month, null for other kinds.
    /// </summary>
    [Description("What a loan repays each month")]
    public decimal? Repayment { get; set; }

    /// <summary>
    /// How many months a loan is repaid over, null for other kinds.
    /// </summary>
    [Description("How many months a loan is repaid over")]
    public int? Months { get; set; }

    /// <summary>
    /// What a loan's deposit costs on the day it's taken out, out of the spending account, null for none.
    /// </summary>
    [Description("What a loan's deposit costs on the day it's taken out")]
    public decimal? Deposit { get; set; }

    /// <summary>
    /// Whether what a loan borrows arrives in the spending account, as a personal loan does, rather than going straight
    /// to the seller, as car finance does. Null for other kinds.
    /// </summary>
    [Description("Whether what a loan borrows arrives in the spending account rather than going to the seller")]
    public bool? ArrivesInAccount { get; set; }
}
