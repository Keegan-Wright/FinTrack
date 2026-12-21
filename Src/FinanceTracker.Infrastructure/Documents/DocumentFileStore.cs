using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;

namespace FinanceTracker.Infrastructure.Documents;

/// <summary>
/// Keeps documents' files in <see cref="DocumentStorageSettings.Folder"/>, one per document named by its id. Each is
/// written to a temporary file then moved into place, so a crash never leaves half a file.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Singleton<IDocumentFileStore>]
public sealed class DocumentFileStore : IDocumentFileStore
{
    /// <summary>
    /// What a document's file name ends with, after its id. Scheduled backups name the files they hold the same, so
    /// they go back as they were.
    /// </summary>
    public const string Extension = ".document";

    private const string TemporaryExtension = ".writing";

    private readonly string _folder;

    /// <param name="settings">Where the files are kept.</param>
    public DocumentFileStore(DocumentStorageSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _folder = settings.Folder;
    }

    /// <inheritdoc/>
    public async Task WriteAsync(Guid documentId, byte[] stored, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stored);
        Directory.CreateDirectory(_folder);

        string path = PathOf(documentId);
        string writing = path + TemporaryExtension;

        try
        {
            await File.WriteAllBytesAsync(writing, stored, cancellationToken);
            File.Move(writing, path, overwrite: true);
        }
        finally
        {
            File.Delete(writing);
        }
    }

    /// <inheritdoc/>
    public Task<byte[]> ReadAsync(Guid documentId, CancellationToken cancellationToken) =>
        File.ReadAllBytesAsync(PathOf(documentId), cancellationToken);

    /// <inheritdoc/>
    public IReadOnlyList<Guid> List()
    {
        if (!Directory.Exists(_folder))
        {
            return [];
        }

        List<Guid> documentIds = [];

        foreach (string path in Directory.EnumerateFiles(_folder, "*" + Extension))
        {
            if (Guid.TryParseExact(Path.GetFileNameWithoutExtension(path), "N", out Guid documentId))
            {
                documentIds.Add(documentId);
            }
        }

        return documentIds;
    }

    /// <inheritdoc/>
    public void Delete(Guid documentId) => File.Delete(PathOf(documentId));

    /// <summary>
    /// Where a document's file is kept.
    /// </summary>
    /// <param name="documentId">The document.</param>
    private string PathOf(Guid documentId) => Path.Combine(_folder, documentId.ToString("N") + Extension);
}
