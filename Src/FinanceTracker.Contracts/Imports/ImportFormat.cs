namespace FinanceTracker.Contracts.Imports;

/// <summary>
/// What kind of file transactions are imported from.
/// </summary>
public enum ImportFormat
{
    /// <summary>
    /// A spreadsheet's comma separated values, with its columns chosen by the user.
    /// </summary>
    Csv,

    /// <summary>
    /// Open Financial Exchange, version 1 or 2, e.g. a bank's Money or Quicken download.
    /// </summary>
    Ofx,

    /// <summary>
    /// Quicken Interchange Format.
    /// </summary>
    Qif
}
