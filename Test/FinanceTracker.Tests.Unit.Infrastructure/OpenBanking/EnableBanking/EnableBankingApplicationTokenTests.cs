using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.OpenBanking.EnableBanking;

namespace FinanceTracker.Tests.Unit.Infrastructure.OpenBanking.EnableBanking;

public class EnableBankingApplicationTokenTests
{
    private const string ApplicationId = "00000000-0000-4000-8000-000000000001";

    private static readonly DateTimeOffset Now = new(2026, 3, 2, 9, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task Current_IsAnRs256JwtNamingTheApplication()
    {
        // Arrange
        using RSA key = RSA.Create(2048);
        EnableBankingApplicationToken subject = new(Configured(key), new MovableTimeProvider(Now));

        // Act
        string token = subject.Current();

        // Assert
        string[] parts = token.Split('.');
        using JsonDocument header = Decode(parts[0]);
        using JsonDocument claims = Decode(parts[1]);

        using (Assert.Multiple())
        {
            await Assert.That(parts.Length).IsEqualTo(3);
            await Assert.That(header.RootElement.GetProperty("typ").GetString()).IsEqualTo("JWT");
            await Assert.That(header.RootElement.GetProperty("alg").GetString()).IsEqualTo("RS256");
            await Assert.That(header.RootElement.GetProperty("kid").GetString()).IsEqualTo(ApplicationId);
            await Assert.That(claims.RootElement.GetProperty("iss").GetString()).IsEqualTo("enablebanking.com");
            await Assert.That(claims.RootElement.GetProperty("aud").GetString()).IsEqualTo("api.enablebanking.com");
            await Assert.That(claims.RootElement.GetProperty("iat").GetInt64()).IsEqualTo(Now.ToUnixTimeSeconds());

            await Assert.That(claims.RootElement.GetProperty("exp").GetInt64())
                .IsEqualTo(Now.AddHours(1).ToUnixTimeSeconds());
        }
    }

    [Test]
    public async Task Current_IsSignedWithThePrivateKey()
    {
        // Arrange
        using RSA key = RSA.Create(2048);
        EnableBankingApplicationToken subject = new(Configured(key), new MovableTimeProvider(Now));

        // Act
        string token = subject.Current();

        // Assert, as Enable Banking checks it, with the public key of the registered certificate
        int lastDot = token.LastIndexOf('.');
        byte[] signedPart = Encoding.ASCII.GetBytes(token[..lastDot]);
        byte[] signature = Base64Url.DecodeFromChars(token.AsSpan(lastDot + 1));
        using RSA publicKey = RSA.Create();
        publicKey.ImportSubjectPublicKeyInfo(key.ExportSubjectPublicKeyInfo(), out _);

        await Assert.That(publicKey.VerifyData(signedPart, signature, HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1)).IsTrue();
    }

    [Test]
    public async Task Current_LaterWithinItsHour_IsTheSameToken()
    {
        // Arrange
        using RSA key = RSA.Create(2048);
        MovableTimeProvider clock = new(Now);
        EnableBankingApplicationToken subject = new(Configured(key), clock);
        string first = subject.Current();

        // Act
        clock.Now = Now.AddMinutes(50);
        string later = subject.Current();

        // Assert
        await Assert.That(later).IsEqualTo(first);
    }

    [Test]
    public async Task Current_CloseToRunningOut_IsANewToken()
    {
        // Arrange
        using RSA key = RSA.Create(2048);
        MovableTimeProvider clock = new(Now);
        EnableBankingApplicationToken subject = new(Configured(key), clock);
        string first = subject.Current();

        // Act
        clock.Now = Now.AddMinutes(56);
        string later = subject.Current();

        // Assert
        using JsonDocument claims = Decode(later.Split('.')[1]);

        using (Assert.Multiple())
        {
            await Assert.That(later).IsNotEqualTo(first);

            await Assert.That(claims.RootElement.GetProperty("iat").GetInt64())
                .IsEqualTo(clock.Now.ToUnixTimeSeconds());
        }
    }

    [Test]
    public async Task Current_NotSetUp_Throws()
    {
        // Arrange
        EnableBankingApplicationToken subject = new(new EnableBankingConfiguration(), new MovableTimeProvider(Now));

        // Act & Assert
        await Assert.That(subject.Current).Throws<InvalidOperationException>();
    }

    private static EnableBankingConfiguration Configured(RSA key) => new()
    {
        ApplicationId = ApplicationId,
        PrivateKeyPem = key.ExportPkcs8PrivateKeyPem(),
        AuthRedirectUrl = new Uri("https://localhost/callback")
    };

    private static JsonDocument Decode(string part) => JsonDocument.Parse(Base64Url.DecodeFromChars(part));

    /// <summary>
    /// A clock a test moves on.
    /// </summary>
    private sealed class MovableTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
