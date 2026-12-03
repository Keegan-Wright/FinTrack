namespace FinanceTracker.Tests.Integration.Performance;

/// <summary>
/// The statements the app ran in its database, see <see cref="DatabaseStatements"/>.
/// </summary>
/// <param name="Calls">How many.</param>
/// <param name="Time">How long they ran for in all.</param>
public sealed record DatabaseUsage(long Calls, TimeSpan Time);
