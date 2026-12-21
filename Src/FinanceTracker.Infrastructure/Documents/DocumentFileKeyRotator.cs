using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common.Encryption;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.Documents;

/// <summary>
/// Re-encrypts documents' files written under an older key with the current one, as
/// <see cref="ContextEncryptionKeyRotator{TContext}"/> does the database's values.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Singleton<IEncryptionKeyRotator>]
public sealed class DocumentFileKeyRotator : IEncryptionKeyRotator
{
    private readonly IDocumentFileStore _documentFileStore;
    private readonly IFileEncryptionService _fileEncryptionService;
    private readonly ILogger<DocumentFileKeyRotator> _logger;

    /// <param name="documentFileStore">Keeps the files.</param>
    /// <param name="fileEncryptionService">Encrypts the files.</param>
    /// <param name="logger">Its logger.</param>
    public DocumentFileKeyRotator(IDocumentFileStore documentFileStore,
        IFileEncryptionService fileEncryptionService, ILogger<DocumentFileKeyRotator> logger)
    {
        _documentFileStore = documentFileStore;
        _fileEncryptionService = fileEncryptionService;
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task<int> RotateAsync(CancellationToken cancellationToken)
    {
        int currentKeyId = _fileEncryptionService.CurrentKeyId;
        int reencrypted = 0;

        foreach (Guid documentId in _documentFileStore.List())
        {
            byte[] stored = await _documentFileStore.ReadAsync(documentId, cancellationToken);

            if (_fileEncryptionService.KeyIdOf(stored) == currentKeyId)
            {
                continue;
            }

            byte[] content = _fileEncryptionService.Decrypt(stored, documentId);

            await _documentFileStore.WriteAsync(documentId, _fileEncryptionService.Encrypt(content, documentId),
                cancellationToken);

            reencrypted++;
        }

        if (reencrypted > 0)
        {
            _logger.LogDocumentFilesReencrypted(reencrypted, currentKeyId);
        }

        return reencrypted;
    }
}
