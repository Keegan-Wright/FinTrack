using System.ComponentModel;

namespace FinanceTracker.Contracts.Imports;

/// <summary>
/// What an import file holds, before anything is saved. The transactions it reads as, and for a CSV its columns and
/// how they were read, so the user can change them.
/// </summary>
public class ImportPreview
{
    /// <summary>
    /// The most transactions <see cref="Rows"/> holds, the first in the file.
    /// </summary>
    public const int MaxRows = 200;

    /// <summary>
    /// The most lines <see cref="Problems"/> holds, the first in the file.
    /// </summary>
    public const int MaxProblems = 50;

    /// <summary>
    /// What kind of file it is.
    /// </summary>
    [Description("What kind of file it is: Csv, Ofx or Qif")]
    public ImportFormat Format { get; init; }

    /// <summary>
    /// How a CSV or QIF file was read, as it was asked or as guessed from it. Null for OFX.
    /// </summary>
    [Description("How a CSV or QIF file was read, its columns, day format and which way round its amounts are")]
    public ImportOptions? Options { get; init; }

    /// <summary>
    /// A CSV's column names, from its header, or Column 1, Column 2 and so on without one.
    /// </summary>
    [Description("A CSV's column names")]
    public List<string> ColumnNames { get; init; } = [];

    /// <summary>
    /// A CSV's first lines as they are, header included, to choose the columns by.
    /// </summary>
    [Description("A CSV's first lines as they are")]
    public List<List<string>> SampleLines { get; init; } = [];

    /// <summary>
    /// How a CSV or QIF file's days could be written, each one reading every day in it, the one used first.
    /// </summary>
    [Description("How a CSV or QIF file's days could be written")]
    public List<string> DateFormats { get; init; } = [];

    /// <summary>
    /// How many transactions it reads as.
    /// </summary>
    [Description("How many transactions it reads as")]
    public int RowCount { get; init; }

    /// <summary>
    /// The first transactions, at most <see cref="MaxRows"/>.
    /// </summary>
    [Description("The first transactions in it")]
    public List<ImportRow> Rows { get; init; } = [];

    /// <summary>
    /// The first day of its transactions, null when it has none.
    /// </summary>
    [Description("The first day of its transactions")]
    public DateOnly? From { get; init; }

    /// <summary>
    /// The last day of its transactions, null when it has none.
    /// </summary>
    [Description("The last day of its transactions")]
    public DateOnly? To { get; init; }

    /// <summary>
    /// All the money coming in.
    /// </summary>
    [Description("All the money coming in")]
    public decimal MoneyIn { get; init; }

    /// <summary>
    /// All the money going out, as a positive amount.
    /// </summary>
    [Description("All the money going out")]
    public decimal MoneyOut { get; init; }

    /// <summary>
    /// How many of its transactions are already in FinTrack, imported before or the same as one synced.
    /// </summary>
    [Description("How many of its transactions are already in FinTrack")]
    public int AlreadyHereCount { get; init; }

    /// <summary>
    /// How many of its transactions might already be in FinTrack, one with the same amount and day but another name.
    /// </summary>
    [Description("How many of its transactions might already be in FinTrack")]
    public int PossiblyHereCount { get; init; }

    /// <summary>
    /// Whether money in and out look the wrong way round. More of the transactions match ones already here when
    /// turned round, or for a card, most of them are money in. Only when the way round can be changed.
    /// </summary>
    [Description("Whether money in and out look the wrong way round")]
    public bool LooksReversed { get; init; }

    /// <summary>
    /// How many lines are left out, as they can't be read or, by their status, didn't go through or are pending.
    /// </summary>
    [Description("How many lines are left out")]
    public int ProblemCount { get; init; }

    /// <summary>
    /// The first lines left out, at most <see cref="MaxProblems"/>.
    /// </summary>
    [Description("The first lines left out, and why")]
    public List<ImportProblem> Problems { get; init; } = [];

    /// <summary>
    /// The account's ISO currency code, which the amounts are taken to be in.
    /// </summary>
    [Description("The account's currency code, which the amounts are taken to be in")]
    public string Currency { get; init; } = string.Empty;

    /// <summary>
    /// The currency the file says it's in when that isn't the account's, null when it says none or the same. Money
    /// isn't converted, so its amounts are still taken as the account's.
    /// </summary>
    [Description("The currency the file says it's in when that isn't the account's, null otherwise")]
    public string? FileCurrency { get; init; }
}
