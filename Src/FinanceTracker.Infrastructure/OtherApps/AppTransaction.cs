namespace FinanceTracker.Infrastructure.OtherApps;

/// <summary>
/// A transaction in another app, or going to one.
/// </summary>
/// <param name="Date">The day it happened.</param>
/// <param name="Description">The bank's description, or who it was with when the app has none.</param>
/// <param name="Amount">The amount, negative for money going out.</param>
internal sealed record AppTransaction(DateOnly Date, string Description, decimal Amount)
{
    /// <summary>
    /// Its id, for one going to another app.
    /// </summary>
    public Guid Id { get; init; }

    /// <summary>
    /// Who it was with, when that's known apart from the description.
    /// </summary>
    public string? Payee { get; init; }

    /// <summary>
    /// Its currency, null when the app doesn't say.
    /// </summary>
    public string? Currency { get; init; }

    /// <summary>
    /// Its categories and tags. None when it's split, its parts have them.
    /// </summary>
    public List<string> Tags { get; init; } = [];

    /// <summary>
    /// Its note, null for none.
    /// </summary>
    public string? Note { get; init; }

    /// <summary>
    /// Its parts when it's split, adding up to it.
    /// </summary>
    public List<AppPart> Parts { get; init; } = [];

    /// <summary>
    /// The other account in the same app it moved money to or from, null when it isn't a transfer between two of
    /// them.
    /// </summary>
    public string? TransferAccount { get; init; }

    /// <summary>
    /// The transfer's other half, for one going to another app with both halves going.
    /// </summary>
    public Guid? PartnerId { get; init; }

    /// <summary>
    /// Every tag on it, its parts' when it's split.
    /// </summary>
    public IEnumerable<string> AllTags => Tags.Concat(Parts.Select(static x => x.Tag).OfType<string>());
}
