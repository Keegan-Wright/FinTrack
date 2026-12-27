namespace FinanceTracker.Infrastructure.OtherApps;

/// <summary>
/// An account in another app, or going to one.
/// </summary>
/// <param name="Name">What it's called.</param>
internal sealed record AppAccount(string Name)
{
    /// <summary>
    /// Its id, for one going to another app.
    /// </summary>
    public Guid Id { get; init; }

    /// <summary>
    /// Its currency, null when the app doesn't say.
    /// </summary>
    public string? Currency { get; init; }

    /// <summary>
    /// What it held before its first transaction, for one going to another app whose balance is known.
    /// </summary>
    public decimal? StartingBalance { get; init; }

    /// <summary>
    /// Its transactions, oldest first.
    /// </summary>
    public List<AppTransaction> Transactions { get; init; } = [];
}
