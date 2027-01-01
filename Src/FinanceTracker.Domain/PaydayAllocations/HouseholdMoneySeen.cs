namespace FinanceTracker.Domain.PaydayAllocations;

/// <summary>
/// The money seen going into a household's shared account, and out of the accounts its payday is shared out from,
/// during a pay period. Taken by each transfer in turn.
/// </summary>
internal sealed class HouseholdMoneySeen
{
    private readonly List<AllocationMoneyIn> _moneyIn;
    private readonly List<AllocationMoneyOut> _moneyOut;

    /// <param name="moneyIn">What arrived.</param>
    /// <param name="moneyOut">What left.</param>
    public HouseholdMoneySeen(IEnumerable<AllocationMoneyIn> moneyIn, IEnumerable<AllocationMoneyOut> moneyOut)
    {
        ArgumentNullException.ThrowIfNull(moneyIn);
        ArgumentNullException.ThrowIfNull(moneyOut);
        _moneyIn = [.. moneyIn.OrderBy(static x => x.On)];
        _moneyOut = [.. moneyOut.OrderBy(static x => x.On)];
    }

    /// <summary>
    /// Takes the money that moved for <paramref name="transfer"/>. Several transactions can add up to it, but a payment
    /// off FinTrack has to be its exact amount, as nothing else says what it was for.
    /// </summary>
    /// <param name="transfer">The transfer.</param>
    public HouseholdMoneyTaken TakeFor(AllocationTransfer transfer)
    {
        ArgumentNullException.ThrowIfNull(transfer);

        return transfer.Kind switch
        {
            AllocationTransferKind.PayIn => TakeIn(transfer),
            AllocationTransferKind.ToAccount or AllocationTransferKind.MoveOn => TakeOut(transfer),
            _ => TakePayment(transfer)
        };
    }

    /// <summary>
    /// Takes what someone paid in, from their account or matched to them by name.
    /// </summary>
    /// <param name="transfer">Their transfer, identified by them.</param>
    private HouseholdMoneyTaken TakeIn(AllocationTransfer transfer)
    {
        HouseholdMoneyTaken taken = new(0, null, null);

        for (int i = 0; i < _moneyIn.Count && taken.Amount < transfer.Amount; i++)
        {
            AllocationMoneyIn money = _moneyIn[i];
            bool fromTheirAccount = money.FromAccountId is not null && money.FromAccountId == transfer.FromAccountId;

            if (money.Amount <= 0 || (!fromTheirAccount && money.FromMemberId != transfer.Id))
            {
                continue;
            }

            decimal amount = Math.Min(money.Amount, transfer.Amount - taken.Amount);
            _moneyIn[i] = money with { Amount = money.Amount - amount };
            taken = new HouseholdMoneyTaken(taken.Amount + amount, money.TransactionId, money.On);
        }

        return taken;
    }

    /// <summary>
    /// Takes what was moved to an account.
    /// </summary>
    /// <param name="transfer">The transfer to it.</param>
    private HouseholdMoneyTaken TakeOut(AllocationTransfer transfer)
    {
        HouseholdMoneyTaken taken = new(0, null, null);

        for (int i = 0; i < _moneyOut.Count && taken.Amount < transfer.Amount; i++)
        {
            AllocationMoneyOut money = _moneyOut[i];

            if (money.Amount <= 0 || money.ToAccountId is null || money.ToAccountId != transfer.ToAccountId ||
                !LeftFrom(money, transfer))
            {
                continue;
            }

            decimal amount = Math.Min(money.Amount, transfer.Amount - taken.Amount);
            _moneyOut[i] = money with { Amount = money.Amount - amount };
            taken = new HouseholdMoneyTaken(taken.Amount + amount, money.TransactionId, money.On);
        }

        return taken;
    }

    /// <summary>
    /// Takes a payment of the transfer's exact amount that didn't go to an account FinTrack sees.
    /// </summary>
    /// <param name="transfer">The transfer off FinTrack.</param>
    private HouseholdMoneyTaken TakePayment(AllocationTransfer transfer)
    {
        AllocationMoneyOut? payment =
            _moneyOut.Find(x => x.ToAccountId is null && x.Amount == transfer.Amount && LeftFrom(x, transfer));

        if (payment is null)
        {
            return new HouseholdMoneyTaken(0, null, null);
        }

        _moneyOut.Remove(payment);

        return new HouseholdMoneyTaken(payment.Amount, payment.TransactionId, payment.On);
    }

    /// <summary>
    /// Whether <paramref name="money"/> left the account <paramref name="transfer"/> does.
    /// </summary>
    /// <param name="money">The money that left.</param>
    /// <param name="transfer">The transfer.</param>
    private static bool LeftFrom(AllocationMoneyOut money, AllocationTransfer transfer) =>
        money.FromAccountId is null || money.FromAccountId == transfer.FromAccountId;
}
