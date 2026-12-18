using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Connections;

namespace FinanceTracker.Domain.OpenBanking.Accounts;

/// <summary>
/// A <see cref="BankAccount"/>'s id with one aggregator. A bank authorised through more than one has an id for the
/// same account with each.
/// </summary>
public sealed class BankAccountLink : Entity
{
    [Obsolete("EF Use Only")]
#pragma warning disable CS8618 // EF Core sets the properties when it materialises the entity
    private BankAccountLink()
    {
    }
#pragma warning restore CS8618

    /// <param name="aggregator">The aggregator.</param>
    /// <param name="externalId">The aggregator's id for the account.</param>
    internal BankAccountLink(BankAggregator aggregator, string externalId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(externalId);

        Aggregator = aggregator;
        ExternalId = externalId;
    }

    /// <summary>
    /// The aggregator.
    /// </summary>
    public BankAggregator Aggregator { get; private set; }

    /// <summary>
    /// The aggregator's id for the account.
    /// </summary>
    public string ExternalId { get; private set; }
}
