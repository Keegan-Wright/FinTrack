using FinanceTracker.Contracts.OtherApps;
using FinanceTracker.Contracts.Services;

namespace FinanceTracker.Infrastructure.OtherApps;

/// <summary>
/// Makes the file that takes the user's data to another app, see <see cref="IExportsService.WriteAppExportAsync"/>.
/// </summary>
public interface IAppExporter
{
    /// <summary>
    /// What the file would hold and what can't go in it.
    /// </summary>
    /// <param name="app">The app it's for.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<AppExportSummary> SummariseAsync(OtherApp app, CancellationToken cancellationToken);

    /// <summary>
    /// Writes the file to <paramref name="destination"/>.
    /// </summary>
    /// <param name="app">The app it's for.</param>
    /// <param name="destination">Where it's written.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task WriteAsync(OtherApp app, Stream destination, CancellationToken cancellationToken);
}
