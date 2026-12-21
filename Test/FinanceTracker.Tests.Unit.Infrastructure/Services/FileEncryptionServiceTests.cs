using System.Buffers.Binary;
using System.Security.Cryptography;
using FinanceTracker.Infrastructure.Common.Encryption;
using FinanceTracker.Tests.Unit.Shared;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services;

public class FileEncryptionServiceTests : UnitTestBase
{
    private static readonly byte[] Content = "%PDF-1.7\nA document for a kettle"u8.ToArray();
    private static readonly Guid FileId = Guid.Parse("0196b3c4-7d2e-7a10-8f00-123456789abc");

    private readonly FileEncryptionService _subject = new(TestEncryptionKeys.Keyring());

    [Test]
    public async Task Encrypt_ThenDecrypt_GivesTheContentBack()
    {
        // Act
        byte[] stored = _subject.Encrypt(Content, FileId);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_subject.Decrypt(stored, FileId)).IsEquivalentTo(Content);
            await Assert.That(stored.AsSpan().IndexOf(Content.AsSpan(0, 8))).IsEqualTo(-1);
        }
    }

    [Test]
    public async Task Encrypt_SameContentTwice_GivesDifferentFiles()
    {
        // Act
        byte[] first = _subject.Encrypt(Content, FileId);
        byte[] second = _subject.Encrypt(Content, FileId);

        // Assert
        await Assert.That(first).IsNotEquivalentTo(second);
    }

    [Test]
    public async Task Encrypt_Empty_RoundTrips()
    {
        // Act
        byte[] stored = _subject.Encrypt([], FileId);

        // Assert
        await Assert.That(_subject.Decrypt(stored, FileId)).IsEmpty();
    }

    [Test]
    public async Task Encrypt_IsInTheDocumentedFormat()
    {
        // Arrange, the key derived as documented, by HKDF-SHA256 from key 1 for files alone
        byte[] key = HKDF.DeriveKey(HashAlgorithmName.SHA256, TestEncryptionKeys.Key(1), 32, [],
            "FinTrack file encryption v1"u8.ToArray());

        // Act
        byte[] stored = _subject.Encrypt(Content, FileId);

        // Assert, FTF1 | key id | nonce | ciphertext | tag, the header and file id authenticated, read independently
        byte[] header = stored[..8];
        byte[] associated = [.. header, .. FileId.ToByteArray()];
        byte[] decrypted = new byte[Content.Length];
        using AesGcm aes = new(key, 16);

        aes.Decrypt(stored.AsSpan(8, 12), stored.AsSpan(20, Content.Length), stored.AsSpan(20 + Content.Length),
            decrypted, associated);

        using (Assert.Multiple())
        {
            await Assert.That(header[..4]).IsEquivalentTo("FTF1"u8.ToArray());
            await Assert.That(BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(4))).IsEqualTo(1);
            await Assert.That(stored.Length).IsEqualTo(8 + 12 + Content.Length + 16);
            await Assert.That(decrypted).IsEquivalentTo(Content);
        }
    }

    [Test]
    public async Task Decrypt_AnotherFilesId_Throws()
    {
        // Arrange, a file copied over another's
        byte[] stored = _subject.Encrypt(Content, FileId);

        // Act & Assert
        await Assert.That(() => _subject.Decrypt(stored, Guid.NewGuid())).Throws<CryptographicException>();
    }

    [Test]
    [Arguments(4)]
    [Arguments(10)]
    [Arguments(25)]
    [Arguments(-1)]
    public async Task Decrypt_AnyByteChanged_Throws(int index)
    {
        // Arrange, the key id, the nonce, the content or the tag
        byte[] stored = _subject.Encrypt(Content, FileId);
        stored[index < 0 ? stored.Length + index : index] ^= 0x01;

        // Act & Assert
        await Assert.That(() => _subject.Decrypt(stored, FileId)).Throws<CryptographicException>();
    }

    [Test]
    public async Task Decrypt_NotInTheFormat_Throws()
    {
        // Act & Assert, an unencrypted file
        await Assert.That(() => _subject.Decrypt(Content, FileId))
            .Throws<CryptographicException>()
            .WithMessageContaining("encrypted format");
    }

    [Test]
    public async Task Decrypt_Truncated_Throws()
    {
        // Arrange
        byte[] stored = _subject.Encrypt(Content, FileId);

        // Act & Assert
        await Assert.That(() => _subject.Decrypt(stored.AsSpan(0, 20), FileId)).Throws<CryptographicException>();
    }

    [Test]
    public async Task Decrypt_KeyNotInTheKeyring_Throws()
    {
        // Arrange
        byte[] stored = new FileEncryptionService(TestEncryptionKeys.Keyring(currentKeyId: 2)).Encrypt(Content, FileId);

        // Act & Assert
        await Assert.That(() => _subject.Decrypt(stored, FileId))
            .Throws<CryptographicException>()
            .WithMessageContaining("key 2");
    }

    [Test]
    public async Task Decrypt_AfterRotation_ReadsFilesUnderTheOldKey()
    {
        // Arrange
        byte[] underKey1 = _subject.Encrypt(Content, FileId);
        FileEncryptionService rotated = new(TestEncryptionKeys.Keyring(currentKeyId: 2, 1, 2));

        // Act
        byte[] decrypted = rotated.Decrypt(underKey1, FileId);
        byte[] underKey2 = rotated.Encrypt(Content, FileId);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(decrypted).IsEquivalentTo(Content);
            await Assert.That(rotated.KeyIdOf(underKey1)).IsEqualTo(1);
            await Assert.That(rotated.KeyIdOf(underKey2)).IsEqualTo(2);
            await Assert.That(rotated.CurrentKeyId).IsEqualTo(2);
        }
    }

    [Test]
    public async Task Encrypt_DoesntUseTheColumnKey()
    {
        // Arrange, the column encryption's key derived from the same key
        byte[] columnKey = HKDF.DeriveKey(HashAlgorithmName.SHA256, TestEncryptionKeys.Key(1), 32, [],
            "FinTrack column encryption v1"u8.ToArray());

        byte[] stored = _subject.Encrypt(Content, FileId);
        byte[] associated = [.. stored[..8], .. FileId.ToByteArray()];
        byte[] decrypted = new byte[Content.Length];
        using AesGcm aes = new(columnKey, 16);

        // Act & Assert
        await Assert.That(() => aes.Decrypt(stored.AsSpan(8, 12), stored.AsSpan(20, Content.Length),
            stored.AsSpan(20 + Content.Length), decrypted, associated)).Throws<CryptographicException>();
    }

    [Test]
    public async Task Constructor_CurrentKeyNotInTheKeyring_Throws()
    {
        // Arrange
        EncryptionConfiguration missing = new() { Keys = TestEncryptionKeys.Keyring().Keys, CurrentKeyId = 3 };

        // Act & Assert
        await Assert.That(() => new FileEncryptionService(missing)).Throws<ArgumentException>();
    }

    [Test]
    public async Task Constructor_KeyOfTheWrongLength_Throws()
    {
        // Arrange
        EncryptionConfiguration wrongLength = new()
        {
            Keys = new Dictionary<int, byte[]> { [1] = new byte[16] },
            CurrentKeyId = 1
        };

        // Act & Assert
        await Assert.That(() => new FileEncryptionService(wrongLength))
            .Throws<ArgumentException>()
            .WithMessageContaining("32 bytes");
    }
}
