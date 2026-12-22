using System.Security.Cryptography;
using System.Text;
using FinanceTracker.Infrastructure.Common.Encryption;
using FinanceTracker.Tests.Unit.Shared;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Backups;

public class BackupPasswordProtectorTests : UnitTestBase
{
    private const string Password = "correct horse battery staple";
    private const int SettingsId = 1;

    private static readonly byte[] TagContent = "Settings to tag"u8.ToArray();

    private readonly BackupPasswordProtector _subject = new(new BackupKeyring(TestEncryptionKeys.Keyring()));

    [Test]
    public async Task Protect_ThenUnprotect_GivesThePasswordBack()
    {
        // Act
        string stored = _subject.Protect(Password, SettingsId);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_subject.Unprotect(stored, SettingsId)).IsEqualTo(Password);
            await Assert.That(stored).StartsWith("1:");
            await Assert.That(stored).DoesNotContain("horse");
        }
    }

    [Test]
    public async Task Protect_SamePasswordTwice_GivesDifferentValues()
    {
        // Act
        string first = _subject.Protect(Password, SettingsId);
        string second = _subject.Protect(Password, SettingsId);

        // Assert
        await Assert.That(first).IsNotEqualTo(second);
    }

    [Test]
    public async Task Protect_IsInTheDocumentedFormat()
    {
        // Arrange, the key derived as documented, by HKDF-SHA256 from key 1 for the backup password alone
        byte[] key = HKDF.DeriveKey(HashAlgorithmName.SHA256, TestEncryptionKeys.Key(1), 32, [],
            "FinTrack backup password v1"u8.ToArray());

        byte[] passwordBytes = Encoding.UTF8.GetBytes(Password);

        // Act
        string stored = _subject.Protect(Password, SettingsId);

        // Assert, keyId:base64(nonce | ciphertext | tag), the row's id little endian authenticated, read independently
        string[] parts = stored.Split(':');
        byte[] payload = Convert.FromBase64String(parts[1]);
        byte[] decrypted = new byte[passwordBytes.Length];
        using AesGcm aes = new(key, 16);

        aes.Decrypt(payload.AsSpan(0, 12), payload.AsSpan(12, passwordBytes.Length),
            payload.AsSpan(12 + passwordBytes.Length), decrypted, [1, 0, 0, 0]);

        using (Assert.Multiple())
        {
            await Assert.That(parts[0]).IsEqualTo("1");
            await Assert.That(payload.Length).IsEqualTo(12 + passwordBytes.Length + 16);
            await Assert.That(decrypted).IsEquivalentTo(passwordBytes);
        }
    }

    [Test]
    public async Task Protect_DoesntUseTheColumnOrFileKeys()
    {
        // Arrange, the other uses' keys derived from the same key
        string stored = _subject.Protect(Password, SettingsId);
        byte[] payload = Convert.FromBase64String(stored.Split(':')[1]);
        int length = payload.Length - 28;

        foreach (byte[] purpose in new[]
                 {
                     "FinTrack column encryption v1"u8.ToArray(), "FinTrack file encryption v1"u8.ToArray(),
                     "FinTrack backup integrity v1"u8.ToArray()
                 })
        {
            byte[] otherKey = HKDF.DeriveKey(HashAlgorithmName.SHA256, TestEncryptionKeys.Key(1), 32, [], purpose);

            using AesGcm aes = new(otherKey, 16);

            // Act & Assert
            await Assert.That(() => aes.Decrypt(payload.AsSpan(0, 12), payload.AsSpan(12, length),
                payload.AsSpan(12 + length), new byte[length], [1, 0, 0, 0])).Throws<CryptographicException>();
        }
    }

    [Test]
    public async Task Unprotect_AnotherRowsId_Throws()
    {
        // Arrange, a password copied over another row's
        string stored = _subject.Protect(Password, SettingsId);

        // Act & Assert
        await Assert.That(() => _subject.Unprotect(stored, 2)).Throws<CryptographicException>();
    }

    [Test]
    [Arguments(0)]
    [Arguments(15)]
    [Arguments(-1)]
    public async Task Unprotect_AnyByteChanged_Throws(int index)
    {
        // Arrange, the nonce, the content or the tag
        string stored = _subject.Protect(Password, SettingsId);
        byte[] payload = Convert.FromBase64String(stored.Split(':')[1]);
        payload[index < 0 ? payload.Length + index : index] ^= 0x01;
        string changed = $"1:{Convert.ToBase64String(payload)}";

        // Act & Assert
        await Assert.That(() => _subject.Unprotect(changed, SettingsId)).Throws<CryptographicException>();
    }

    [Test]
    [Arguments("")]
    [Arguments("not encrypted")]
    [Arguments("x:AAAA")]
    [Arguments("1:not base64!")]
    public async Task Unprotect_NotInTheFormat_Throws(string stored)
    {
        // Act & Assert
        await Assert.That(() => _subject.Unprotect(stored, SettingsId))
            .Throws<CryptographicException>()
            .WithMessageContaining("encrypted format");
    }

    [Test]
    public async Task Unprotect_KeyNotInTheKeyRing_Throws()
    {
        // Arrange
        string stored = new BackupPasswordProtector(new BackupKeyring(TestEncryptionKeys.Keyring(currentKeyId: 2)))
            .Protect(Password, SettingsId);

        // Act & Assert
        await Assert.That(() => _subject.Unprotect(stored, SettingsId))
            .Throws<CryptographicException>()
            .WithMessageContaining("key 2");
    }

    [Test]
    public async Task Unprotect_AfterRotation_ReadsPasswordsUnderTheOldKey()
    {
        // Arrange
        string underKey1 = _subject.Protect(Password, SettingsId);
        BackupPasswordProtector rotated = new(new BackupKeyring(TestEncryptionKeys.Keyring(currentKeyId: 2, 1, 2)));

        // Act
        string password = rotated.Unprotect(underKey1, SettingsId);
        string underKey2 = rotated.Protect(Password, SettingsId);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(password).IsEqualTo(Password);
            await Assert.That(rotated.KeyIdOf(underKey1)).IsEqualTo(1);
            await Assert.That(rotated.KeyIdOf(underKey2)).IsEqualTo(2);
            await Assert.That(rotated.CurrentKeyId).IsEqualTo(2);
        }
    }

    [Test]
    public async Task ComputeTag_IsAnHmacUnderTheIntegrityKey()
    {
        // Arrange, the key derived as documented, by HKDF-SHA256 from key 1 for the settings' tag alone
        byte[] key = HKDF.DeriveKey(HashAlgorithmName.SHA256, TestEncryptionKeys.Key(1), 32, [],
            "FinTrack backup integrity v1"u8.ToArray());

        string expected = $"1:{Convert.ToBase64String(HMACSHA256.HashData(key, TagContent))}";

        // Act
        string tag = _subject.ComputeTag(TagContent);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(tag).IsEqualTo(expected);
            await Assert.That(_subject.IsTagValid(tag, TagContent)).IsTrue();
        }
    }

    [Test]
    public async Task IsTagValid_ContentChanged_IsFalse()
    {
        // Arrange
        string tag = _subject.ComputeTag(TagContent);

        // Act & Assert
        await Assert.That(_subject.IsTagValid(tag, "Other settings"u8.ToArray())).IsFalse();
    }

    [Test]
    public async Task IsTagValid_TheColumnKeysRowTag_IsFalse()
    {
        // Arrange, a tag made with the column keys' row integrity key from the same key
        string columnTag = new ColumnEncryptionService(TestEncryptionKeys.Keyring()).ComputeRowTag(TagContent);

        // Act & Assert
        await Assert.That(_subject.IsTagValid(columnTag, TagContent)).IsFalse();
    }

    [Test]
    [Arguments("")]
    [Arguments("1:not base64!")]
    [Arguments("3:AAAA")]
    public async Task IsTagValid_NotATagOrUnknownKey_IsFalse(string tag)
    {
        // Act & Assert
        await Assert.That(_subject.IsTagValid(tag, TagContent)).IsFalse();
    }

    [Test]
    public async Task IsTagValid_AfterRotation_ChecksTagsUnderTheOldKey()
    {
        // Arrange
        string underKey1 = _subject.ComputeTag(TagContent);
        BackupPasswordProtector rotated = new(new BackupKeyring(TestEncryptionKeys.Keyring(currentKeyId: 2, 1, 2)));

        // Act & Assert
        using (Assert.Multiple())
        {
            await Assert.That(rotated.IsTagValid(underKey1, TagContent)).IsTrue();
            await Assert.That(rotated.ComputeTag(TagContent)).StartsWith("2:");
        }
    }

    [Test]
    public async Task Constructor_CurrentKeyNotInTheKeyRing_Throws()
    {
        // Arrange
        EncryptionConfiguration missing = new() { Keys = TestEncryptionKeys.Keyring().Keys, CurrentKeyId = 3 };

        // Act & Assert
        await Assert.That(() => new BackupPasswordProtector(new BackupKeyring(missing))).Throws<ArgumentException>();
    }
}
