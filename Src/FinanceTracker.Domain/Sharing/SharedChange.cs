namespace FinanceTracker.Domain.Sharing;

/// <summary>
/// What someone did to a thing they don't own.
/// </summary>
public enum SharedChange
{
    /// <summary>
    /// They added it.
    /// </summary>
    Added = 0,

    /// <summary>
    /// They changed it.
    /// </summary>
    Changed = 1,

    /// <summary>
    /// They removed it.
    /// </summary>
    Removed = 2
}
