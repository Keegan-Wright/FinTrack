using System.ComponentModel;

namespace FinanceTracker.Contracts.Imports;

/// <summary>
/// How an import file reads. For a CSV, which of its columns hold what, counted from 0, the amount being either one
/// column or money in and money out in two. For a CSV or QIF, how its days are written and which way round its
/// amounts are. An OFX file says all of this itself.
/// </summary>
public class ImportOptions
{
    /// <summary>
    /// Whether the first line names the columns rather than being a transaction.
    /// </summary>
    [Description("Whether the first line names the columns")]
    public bool HasHeader { get; set; } = true;

    /// <summary>
    /// The column with each transaction's day.
    /// </summary>
    [Description("The column with the day, counted from 0")]
    public int? Date { get; set; }

    /// <summary>
    /// The column with what each transaction was, usually who it was with.
    /// </summary>
    [Description("The column with the description, counted from 0")]
    public int? Description { get; set; }

    /// <summary>
    /// The column with each transaction's amount, negative for money going out.
    /// </summary>
    [Description("The column with the amount, counted from 0")]
    public int? Amount { get; set; }

    /// <summary>
    /// The column with money coming in, when in and out are in two columns.
    /// </summary>
    [Description("The column with money in, counted from 0")]
    public int? MoneyIn { get; set; }

    /// <summary>
    /// The column with money going out, when in and out are in two columns.
    /// </summary>
    [Description("The column with money out, counted from 0")]
    public int? MoneyOut { get; set; }

    /// <summary>
    /// The column with the bank's reference for each transaction, if there is one.
    /// </summary>
    [Description("The column with the bank's reference, counted from 0")]
    public int? Reference { get; set; }

    /// <summary>
    /// The column saying whether each transaction went through, e.g. Completed, Pending or Reverted. Those still
    /// pending or that didn't go through are left out.
    /// </summary>
    [Description("The column saying whether each went through, counted from 0")]
    public int? Status { get; set; }

    /// <summary>
    /// How the days are written, e.g. <c>dd/MM/yyyy</c>, null to work it out from the file.
    /// </summary>
    [Description("How the days are written, e.g. dd/MM/yyyy")]
    public string? DateFormat { get; set; }

    /// <summary>
    /// Whether money going out is written as a positive amount, as some card exports do.
    /// </summary>
    [Description("Whether money going out is written as positive")]
    public bool MoneyOutIsPositive { get; set; }
}
