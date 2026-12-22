namespace FinanceTracker.Infrastructure.Caching;

/// <summary>
/// A user's data version and when it last moved on.
/// </summary>
/// <param name="Number">The version, never handed out twice while the app runs.</param>
/// <param name="ChangedAt">When the user's data was last saved.</param>
internal readonly record struct UserDataVersion(long Number, DateTimeOffset ChangedAt);
