using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;

namespace FinanceTracker.Infrastructure.OpenBanking.EnableBanking;

/// <inheritdoc cref="IEnableBankingApplicationToken"/>
/// <remarks>
/// An RS256 JWT, as Enable Banking asks. Its header names the application in <c>kid</c>, and its claims are the fixed
/// issuer and audience with when it was made and when it runs out, which may be at most a day apart.
/// </remarks>
[InjectionCategory(InjectionCategoryType.External, ServiceDestinationType.Server)]
[Singleton<IEnableBankingApplicationToken>]
public sealed class EnableBankingApplicationToken : IEnableBankingApplicationToken
{
    /// <summary>
    /// Who a token says made it, always the same.
    /// </summary>
    public const string Issuer = "enablebanking.com";

    /// <summary>
    /// Who a token is for, always the same.
    /// </summary>
    public const string Audience = "api.enablebanking.com";

    /// <summary>
    /// How long each token lasts, well inside the day Enable Banking allows.
    /// </summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(1);

    /// <summary>
    /// How long before it runs out a token is replaced, so one never runs out mid request.
    /// </summary>
    private static readonly TimeSpan RenewBefore = TimeSpan.FromMinutes(5);

    private readonly EnableBankingConfiguration _enableBankingConfiguration;
    private readonly TimeProvider _timeProvider;
    private readonly Lock _signing = new();
    private string? _token;
    private DateTimeOffset _expiresAt;

    /// <param name="enableBankingConfiguration">Enable Banking's settings.</param>
    /// <param name="timeProvider">The clock.</param>
    public EnableBankingApplicationToken(EnableBankingConfiguration enableBankingConfiguration,
        TimeProvider timeProvider)
    {
        _enableBankingConfiguration = enableBankingConfiguration;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public string Current()
    {
        lock (_signing)
        {
            DateTimeOffset now = _timeProvider.GetUtcNow();

            if (_token is null || now >= _expiresAt - RenewBefore)
            {
                _expiresAt = now + Lifetime;
                _token = Sign(now, _expiresAt);
            }

            return _token;
        }
    }

    /// <summary>
    /// A new token made at <paramref name="issuedAt"/> that runs out at <paramref name="expiresAt"/>.
    /// </summary>
    /// <param name="issuedAt">When it's made.</param>
    /// <param name="expiresAt">When it runs out.</param>
    private string Sign(DateTimeOffset issuedAt, DateTimeOffset expiresAt)
    {
        if (!_enableBankingConfiguration.IsConfigured)
        {
            throw new InvalidOperationException("Enable Banking isn't set up.");
        }

        Dictionary<string, object> header = new()
        {
            ["typ"] = "JWT",
            ["alg"] = "RS256",
            ["kid"] = _enableBankingConfiguration.ApplicationId
        };
        Dictionary<string, object> claims = new()
        {
            ["iss"] = Issuer,
            ["aud"] = Audience,
            ["iat"] = issuedAt.ToUnixTimeSeconds(),
            ["exp"] = expiresAt.ToUnixTimeSeconds()
        };

        string signedPart = $"{Encode(header)}.{Encode(claims)}";

        using RSA privateKey = RSA.Create();
        privateKey.ImportFromPem(_enableBankingConfiguration.PrivateKeyPem);

        byte[] signature = privateKey.SignData(Encoding.ASCII.GetBytes(signedPart), HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);

        return $"{signedPart}.{Base64Url.EncodeToString(signature)}";
    }

    /// <summary>
    /// A JWT part, its JSON in unpadded base64url.
    /// </summary>
    /// <param name="part">The header or claims.</param>
    private static string Encode(Dictionary<string, object> part) =>
        Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(part));
}
