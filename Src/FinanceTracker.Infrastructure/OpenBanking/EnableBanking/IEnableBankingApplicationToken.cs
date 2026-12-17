namespace FinanceTracker.Infrastructure.OpenBanking.EnableBanking;

/// <summary>
/// The token every Enable Banking request is sent with. It's a JWT FinTrack signs itself with the private key its
/// registered certificate is for, rather than one Enable Banking issues.
/// </summary>
public interface IEnableBankingApplicationToken
{
    /// <summary>
    /// A token that lasts a while yet, signed again once the last is close to running out.
    /// </summary>
    /// <exception cref="InvalidOperationException">Enable Banking isn't set up.</exception>
    string Current();
}
