using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Transactions;

namespace FinanceTracker.Domain.UnusualActivity;

/// <summary>
/// Finds payments worth a second look in what a sync brought in. A payment that looks charged twice, a bank charge,
/// and a payment to a bill the user ended. Only money out that counts as spending and has booked, as a pending
/// payment is replaced by its booked one.
/// </summary>
public static class UnusualActivityChecker
{
    /// <summary>
    /// How many days apart two payments can be and still look like one charged twice.
    /// </summary>
    public const int DuplicateDays = 2;

    /// <summary>
    /// The transaction categories banks give charges, overdraft fees and interest charged.
    /// </summary>
    private static readonly HashSet<string> ChargeCategories = new(StringComparer.OrdinalIgnoreCase)
    {
        "FEE_CHARGE", "INTEREST"
    };

    /// <summary>
    /// The classification banks give charges.
    /// </summary>
    private static readonly HashSet<string> ChargeClassifications = new(StringComparer.OrdinalIgnoreCase)
    {
        "Bank charges", "Bank Fees"
    };

    /// <summary>
    /// Words in a description that only a bank's own charge has. Foreign transaction fees are left out, as how banks
    /// show them isn't known.
    /// </summary>
    private static readonly string[] ChargeWords =
    [
        "OVERDRAFT FEE", "OVERDRAFT INTEREST", "OVERDRAFT CHARGE", "UNARRANGED OVERDRAFT", "ARRANGED OVERDRAFT",
        "INTEREST CHARGED", "OD INTEREST", "ACCOUNT FEE", "MONTHLY FEE", "MONTHLY ACCOUNT FEE", "SERVICE CHARGE",
        "LATE FEE", "LATE PAYMENT FEE", "UNPAID ITEM", "RETURNED ITEM", "PAID ITEM FEE", "BANK CHARGE"
    ];

    /// <summary>
    /// Pairs of payments with the same amount and description on the same account, within <see cref="DuplicateDays"/>
    /// of each other, where the later is new. A run of three gives each later one against the one before it.
    /// </summary>
    /// <param name="recent">The payments to look among, the new ones and those in the days before them.</param>
    /// <param name="isNew">Whether a payment came in with this sync.</param>
    public static IReadOnlyList<DuplicatePayment> Duplicates(IEnumerable<BankTransaction> recent,
        Func<BankTransaction, bool> isNew)
    {
        ArgumentNullException.ThrowIfNull(recent);
        ArgumentNullException.ThrowIfNull(isNew);

        List<DuplicatePayment> duplicates = [];

        IEnumerable<IGrouping<(Guid, decimal, string), BankTransaction>> alike = recent
            .Where(IsSpending)
            .GroupBy(static x => (x.AccountId, x.Amount, Normalise(x.Description)));

        foreach (IGrouping<(Guid, decimal, string), BankTransaction> group in alike)
        {
            List<BankTransaction> ordered = group.OrderBy(static x => x.OccurredAt).ThenBy(static x => x.Id).ToList();
            for (int index = 1; index < ordered.Count; index++)
            {
                BankTransaction earlier = ordered[index - 1];
                BankTransaction later = ordered[index];

                if (isNew(later) && (later.OccurredAt - earlier.OccurredAt).TotalDays <= DuplicateDays)
                {
                    duplicates.Add(new DuplicatePayment(earlier, later));
                }
            }
        }

        return duplicates;
    }

    /// <summary>
    /// Whether <paramref name="transaction"/> is the bank charging the user, an overdraft fee, account fee or interest
    /// charged. By the bank's category and classification first, then words in its description.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    public static bool IsBankCharge(BankTransaction transaction)
    {
        ArgumentNullException.ThrowIfNull(transaction);

        if (!IsSpending(transaction))
        {
            return false;
        }

        if (ChargeCategories.Contains(transaction.Category) ||
            transaction.ProviderClassifications.Any(ChargeClassifications.Contains))
        {
            return true;
        }

        string description = Normalise(transaction.Description);
        return ChargeWords.Any(word => description.Contains(word, StringComparison.Ordinal));
    }

    /// <summary>
    /// The bill the user ended that <paramref name="transaction"/> pays, after the day it ended, null when there's
    /// none.
    /// It pays one when it's from the bill's account, to its payee, and within
    /// <see cref="BillMatcher.AmountBandPercent"/> of what it last cost.
    /// </summary>
    /// <param name="bills">The user's bills.</param>
    /// <param name="transaction">The transaction.</param>
    /// <param name="timeZone">Where the user is, so a payment falls on the day it was where they are.</param>
    public static Bill? EndedBillCharged(IEnumerable<Bill> bills, BankTransaction transaction, TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(bills);
        ArgumentNullException.ThrowIfNull(transaction);

        if (!IsSpending(transaction))
        {
            return null;
        }

        DateOnly day = transaction.OccurredAt.LocalDayIn(timeZone);

        foreach (Bill bill in bills)
        {
            if (!bill.EndedByUser || bill.EndedOn is not { } endedOn || day <= endedOn ||
                bill.AccountId != transaction.AccountId || !BillMatcher.IsPaidTo(bill, transaction))
            {
                continue;
            }

            decimal expected = bill.ExpectedOn(endedOn);
            if (Math.Abs(-transaction.Amount - expected) * 100 <= expected * BillMatcher.AmountBandPercent)
            {
                return bill;
            }
        }

        return null;
    }

    /// <summary>
    /// Whether it's booked money out that counts as spending, not a move between the user's own accounts.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    private static bool IsSpending(BankTransaction transaction) =>
        transaction.Amount < 0 && !transaction.IsPending && transaction.CountsAsIncomeOrSpending;

    /// <summary>
    /// Upper case with single spaces, so <c>Corner  shop</c> and <c>CORNER SHOP</c> read the same.
    /// </summary>
    /// <param name="text">The text.</param>
    private static string Normalise(string text) =>
        string.Join(' ', text.Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();
}
