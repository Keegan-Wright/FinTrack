using System.Buffers.Binary;
using System.Security.Cryptography;
using FinanceTracker.Infrastructure.Common.Encryption;
using FinanceTracker.Tests.Unit.Shared;

namespace FinanceTracker.Tests.Unit.Infrastructure.Caching;

public class CacheEncryptionServiceTests : UnitTestBase
{
    private const string CacheKey = "fintrack:result:0196b3c47d2e7a108f00123456789abc:budget-spent:e0";

    private static readonly byte[] Content = """{"spent":123.45}"""u8.ToArray();

    private readonly CacheEncryptionService _subject = new(TestEncryptionKeys.Keyring());

    [Test]
    public async Task Encrypt_ThenDecrypt_GivesTheContentBack()
    {
        // Act
        byte[] stored = _subject.Encrypt(Content, CacheKey);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_subject.Decrypt(stored, CacheKey)).IsEquivalentTo(Content);
            await Assert.That(stored.AsSpan().IndexOf("123.45"u8)).IsEqualTo(-1);
        }
    }

    [Test]
    public async Task Encrypt_SameContentTwice_GivesDifferentEntries()
    {
        // Act
        byte[] first = _subject.Encrypt(Content, CacheKey);
        byte[] second = _subject.Encrypt(Content, CacheKey);

        // Assert
        await Assert.That(first).IsNotEquivalentTo(second);
    }

    [Test]
    public async Task Decrypt_UnderAnotherKey_Throws()
    {
        // Arrange, the same entry read back as another user's
        byte[] stored = _subject.Encrypt(Content, CacheKey);
        string otherUsersKey = CacheKey.Replace("0196b3c4", "0196b3c5", StringComparison.Ordinal);

        // Act and Assert
        await Assert.That(() => _subject.Decrypt(stored, otherUsersKey)).Throws<CryptographicException>();
    }

    [Test]
    public async Task Decrypt_Changed_Throws()
    {
        // Arrange
        byte[] stored = _subject.Encrypt(Content, CacheKey);
        stored[^1] ^= 1;

        // Act and Assert
        await Assert.That(() => _subject.Decrypt(stored, CacheKey)).Throws<CryptographicException>();
    }

    [Test]
    public async Task Decrypt_TooShort_Throws()
    {
        // Act and Assert
        await Assert.That(() => _subject.Decrypt(new byte[8], CacheKey)).Throws<CryptographicException>();
    }

    [Test]
    public async Task Encrypt_IsInTheDocumentedFormat()
    {
        // Arrange, the key derived as documented, by HKDF-SHA256 from key 1 for the cache alone
        byte[] key = HKDF.DeriveKey(HashAlgorithmName.SHA256, TestEncryptionKeys.Key(1), 32, [],
            "FinTrack cache encryption v1"u8.ToArray());

        // Act
        byte[] stored = _subject.Encrypt(Content, CacheKey);

        // Assert, key id | nonce | ciphertext | tag, with the key id and cache key authenticated
        byte[] associatedData = [.. stored.AsSpan(0, 4), .. System.Text.Encoding.UTF8.GetBytes(CacheKey)];
        byte[] content = new byte[Content.Length];

        using (AesGcm aes = new(key, 16))
        {
            aes.Decrypt(stored.AsSpan(4, 12), stored.AsSpan(16, Content.Length), stored.AsSpan(16 + Content.Length),
                content, associatedData);
        }

        using (Assert.Multiple())
        {
            await Assert.That(BinaryPrimitives.ReadInt32LittleEndian(stored)).IsEqualTo(1);
            await Assert.That(content).IsEquivalentTo(Content);
        }
    }
}
