using FinanceTracker.Infrastructure.Imports;

namespace FinanceTracker.Infrastructure.OtherApps;

/// <summary>
/// A line of Firefly III's transactions that reads.
/// </summary>
/// <param name="Line">The line.</param>
/// <param name="Day">The day it happened.</param>
/// <param name="Amount">How much moved, without a sign.</param>
internal sealed record FireflyLine(CsvLine Line, DateOnly Day, decimal Amount);
