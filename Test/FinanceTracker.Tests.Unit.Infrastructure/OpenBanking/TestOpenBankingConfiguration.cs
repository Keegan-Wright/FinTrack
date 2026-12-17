using FinanceTracker.Infrastructure;

namespace FinanceTracker.Tests.Unit.Infrastructure.OpenBanking;

/// <summary>
/// Aggregator settings for tests, with every value set.
/// </summary>
internal static class TestOpenBankingConfiguration
{
    /// <summary>
    /// TrueLayer set up against example addresses.
    /// </summary>
    public static TrueLayerOpenBankingConfiguration TrueLayer => new()
    {
        BaseAuthUrl = new Uri("https://auth.example.com/"),
        BaseDataUrl = new Uri("https://data.example.com/"),
        AuthRedirectUrl = new Uri("https://localhost/callback"),
        ClientId = "client-id",
        ClientSecret = "client-secret",
        PublicIpAddress = "127.0.0.1"
    };
}
