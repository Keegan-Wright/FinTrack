using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Client.Components.Transactions;

/// <summary>
/// The transactions the user has chosen to change at once, those ticked or every one the filters match.
/// </summary>
public sealed class TransactionChoice
{
    private readonly HashSet<Guid> _chosen = [];

    /// <summary>
    /// Whether the user is choosing transactions.
    /// </summary>
    public bool Choosing { get; private set; }

    /// <summary>
    /// Whether every transaction the filters match is chosen, ticked or not.
    /// </summary>
    public bool AllMatching { get; private set; }

    /// <summary>
    /// How many are ticked.
    /// </summary>
    public int TickedCount => _chosen.Count;

    /// <summary>
    /// Starts choosing, with none chosen.
    /// </summary>
    public void Start()
    {
        Choosing = true;
        Clear();
    }

    /// <summary>
    /// Stops choosing, unticking them all.
    /// </summary>
    public void Stop()
    {
        Choosing = false;
        Clear();
    }

    /// <summary>
    /// Unticks them all and stops choosing every match, still choosing, e.g. as what's ticked may not match new
    /// filters.
    /// </summary>
    public void Clear()
    {
        _chosen.Clear();
        AllMatching = false;
    }

    /// <summary>
    /// Chooses every transaction the filters match.
    /// </summary>
    public void ChooseAllMatching() => AllMatching = true;

    /// <summary>
    /// Whether a transaction is chosen.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    public bool IsChosen(Transaction transaction) => AllMatching || _chosen.Contains(transaction.TransactionId);

    /// <summary>
    /// Ticks a transaction, or unticks it. Left as it is while every match is chosen.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    public void Toggle(Transaction transaction)
    {
        if (AllMatching)
        {
            return;
        }

        if (!_chosen.Remove(transaction.TransactionId))
        {
            _chosen.Add(transaction.TransactionId);
        }
    }

    /// <summary>
    /// How many the change is for.
    /// </summary>
    /// <param name="totalCount">How many the filters match, null when not known yet.</param>
    public int Count(int? totalCount)
    {
        if (AllMatching)
        {
            return totalCount ?? 0;
        }

        return _chosen.Count;
    }

    /// <summary>
    /// The change for the transactions chosen, every one the filters match or those ticked.
    /// </summary>
    /// <param name="asked">The change.</param>
    /// <param name="filter">What the filters match.</param>
    public ChangeTransactions For(ChangeTransactions asked, FilterTransactions filter)
    {
        if (AllMatching)
        {
            return new ChangeTransactions
            {
                Filter = filter,
                Change = asked.Change,
                TagIds = asked.TagIds,
                BillId = asked.BillId,
                DebtId = asked.DebtId,
                AssetId = asked.AssetId,
                From = asked.From
            };
        }

        return new ChangeTransactions
        {
            TransactionIds = _chosen.ToList(),
            Change = asked.Change,
            TagIds = asked.TagIds,
            BillId = asked.BillId,
            DebtId = asked.DebtId,
            AssetId = asked.AssetId,
            From = asked.From
        };
    }
}
