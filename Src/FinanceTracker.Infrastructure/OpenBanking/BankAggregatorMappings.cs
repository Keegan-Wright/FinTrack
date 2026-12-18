using FinanceTracker.Contracts.OpenBanking;
using FinanceTracker.Domain.OpenBanking.Connections;

namespace FinanceTracker.Infrastructure.OpenBanking;

/// <summary>
/// Maps an aggregator between the domain's name for it and the one clients see.
/// </summary>
public static class BankAggregatorMappings
{
    extension(BankAggregator aggregator)
    {
        /// <summary>
        /// The aggregator as clients see it.
        /// </summary>
        public OpenBankingAggregator ToContract() => aggregator switch
        {
            BankAggregator.EnableBanking => OpenBankingAggregator.EnableBanking,
            BankAggregator.Plaid => OpenBankingAggregator.Plaid,
            _ => OpenBankingAggregator.TrueLayer
        };
    }

    extension(OpenBankingAggregator aggregator)
    {
        /// <summary>
        /// The aggregator as the domain knows it.
        /// </summary>
        public BankAggregator ToDomain() => aggregator switch
        {
            OpenBankingAggregator.EnableBanking => BankAggregator.EnableBanking,
            OpenBankingAggregator.Plaid => BankAggregator.Plaid,
            _ => BankAggregator.TrueLayer
        };
    }
}
