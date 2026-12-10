namespace FinanceTracker.Infrastructure.Common.Encryption;

/// <summary>
/// Re-encrypts something kept under an older key with the current one, e.g. a context's tables or documents' files.
/// Every one registered runs at startup once the migrations have, so rotating a key is to add it to the keyring, make
/// it current and restart. Old keys can be removed from the keyring once they've run.
/// </summary>
public interface IEncryptionKeyRotator
{
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>How many rows or files were re-encrypted.</returns>
    Task<int> RotateAsync(CancellationToken cancellationToken);
}
