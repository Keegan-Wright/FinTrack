namespace FinanceTracker.Contracts.OpenBanking;

/// <summary>
/// How an <see cref="OpenBankingAggregator"/> is shown.
/// </summary>
public static class OpenBankingAggregatorExtensions
{
    extension(OpenBankingAggregator aggregator)
    {
        /// <summary>
        /// The service's name as people know it, e.g. Enable Banking.
        /// </summary>
        public string DisplayName => aggregator switch
        {
            OpenBankingAggregator.EnableBanking => "Enable Banking",
            OpenBankingAggregator.Plaid => "Plaid",
            _ => "TrueLayer"
        };
    }
}
