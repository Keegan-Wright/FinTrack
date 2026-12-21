using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.OpenBanking.Transfers;
using FinanceTracker.Domain.PaydayAllocations;
using FinanceTracker.Domain.TaxYears;

namespace FinanceTracker.Tests.Unit.Domain.TaxYears;

[Category("Domain")]
public class TaxYearAllowancesTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly BankAccount Isa = Account("Cash ISA");
    private static readonly BankAccount OtherIsa = Account("Stocks ISA");
    private static readonly BankAccount Saver = Account("Saver");
    private static readonly BankAccount Joint = Account("Joint saver");
    private static readonly TaxYear Year = new(2026);
    private static readonly HashSet<Guid> IsaIds = [Isa.Id, OtherIsa.Id];
    private static readonly HashSet<Guid> JointIds = [Joint.Id];

    [Test]
    public async Task IsaPaidIn_MoneyIn_CountsByAccount()
    {
        // Arrange
        List<BankTransaction> transactions =
        [
            Paid(Isa, 5_000m, new DateOnly(2026, 4, 6)),
            Paid(Isa, 2_000m, new DateOnly(2027, 4, 5)),
            Paid(OtherIsa, 1_000m, new DateOnly(2026, 9, 1))
        ];

        // Act
        Dictionary<Guid, decimal> paidIn = IsaPaidIn(transactions);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(paidIn[Isa.Id]).IsEqualTo(7_000m);
            await Assert.That(paidIn[OtherIsa.Id]).IsEqualTo(1_000m);
        }
    }

    [Test]
    public async Task IsaPaidIn_OutsideTheYear_IsLeftOut()
    {
        // Arrange
        List<BankTransaction> transactions =
        [
            Paid(Isa, 5_000m, new DateOnly(2026, 4, 5)),
            Paid(Isa, 2_000m, new DateOnly(2027, 4, 6))
        ];

        // Act, Assert
        await Assert.That(IsaPaidIn(transactions)).IsEmpty();
    }

    [Test]
    public async Task IsaPaidIn_InterestWithdrawalsPendingAndOtherAccounts_AreLeftOut()
    {
        // Arrange
        List<BankTransaction> transactions =
        [
            Interest(Isa, 30m, new DateOnly(2026, 6, 1)),
            Paid(Isa, -500m, new DateOnly(2026, 6, 1)),
            Paid(Isa, 800m, new DateOnly(2026, 6, 1), pending: true),
            Paid(Saver, 900m, new DateOnly(2026, 6, 1))
        ];

        // Act, Assert
        await Assert.That(IsaPaidIn(transactions)).IsEmpty();
    }

    [Test]
    public async Task IsaPaidIn_MovedFromAnotherIsa_IsLeftOut_ButFromAnotherAccountCounts()
    {
        // Arrange
        BankTransaction fromIsa = Paid(Isa, 3_000m, new DateOnly(2026, 6, 1));
        fromIsa.DecideTransfer(TransferInfo.Matched(TransferReason.MirrorPair, null, OtherIsa.Id, DateTime.UtcNow));
        BankTransaction fromSaver = Paid(Isa, 1_000m, new DateOnly(2026, 6, 2));
        fromSaver.DecideTransfer(TransferInfo.Matched(TransferReason.MirrorPair, null, Saver.Id, DateTime.UtcNow));

        // Act
        Dictionary<Guid, decimal> paidIn = IsaPaidIn([fromIsa, fromSaver]);

        // Assert
        await Assert.That(paidIn[Isa.Id]).IsEqualTo(1_000m);
    }

    [Test]
    public async Task InterestEarned_OutsideIsas_CountsByAccount()
    {
        // Arrange
        List<BankTransaction> transactions =
        [
            Interest(Saver, 12.34m, new DateOnly(2026, 5, 1)),
            Interest(Saver, 10m, new DateOnly(2026, 6, 1)),
            Interest(Isa, 50m, new DateOnly(2026, 6, 1))
        ];

        // Act
        Dictionary<Guid, decimal> earned = InterestEarned(transactions);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(earned[Saver.Id]).IsEqualTo(22.34m);
            await Assert.That(earned.ContainsKey(Isa.Id)).IsFalse();
        }
    }

    [Test]
    public async Task InterestEarned_JointAccount_CountsHalf()
    {
        // Arrange
        List<BankTransaction> transactions = [Interest(Joint, 10.01m, new DateOnly(2026, 5, 1))];

        // Act
        Dictionary<Guid, decimal> earned = InterestEarned(transactions);

        // Assert
        await Assert.That(earned[Joint.Id]).IsEqualTo(5.01m);
    }

    [Test]
    public async Task InterestEarned_MarkedByTheUser_Counts_AndUnmarkedDoesnt()
    {
        // Arrange
        BankTransaction missed = Paid(Saver, 8m, new DateOnly(2026, 5, 1));
        missed.ChooseInterest(true);
        BankTransaction wrong = Interest(Saver, 100m, new DateOnly(2026, 5, 2));
        wrong.ChooseInterest(false);

        // Act
        Dictionary<Guid, decimal> earned = InterestEarned([missed, wrong]);

        // Assert
        await Assert.That(earned[Saver.Id]).IsEqualTo(8m);
    }

    [Test]
    public async Task InterestEarned_OutsideTheYearOrPending_IsLeftOut()
    {
        // Arrange
        List<BankTransaction> transactions =
        [
            Interest(Saver, 5m, new DateOnly(2026, 4, 5)),
            Interest(Saver, 5m, new DateOnly(2026, 5, 1), pending: true)
        ];

        // Act, Assert
        await Assert.That(InterestEarned(transactions)).IsEmpty();
    }

    [Test]
    public async Task IsaAssetPaidIn_LinkedPaymentsPaydayLinesAndElsewhere_AddUp()
    {
        // Arrange, 500 out of the saver into the ISA, a 200 payday line done, and 1,000 paid in elsewhere
        List<BankTransaction> linked = [Paid(Saver, -500m, new DateOnly(2026, 5, 1))];
        List<AllocationMonthLine> lines = [Line(200m, new DateOnly(2026, 6, 1))];

        // Act
        decimal paidIn = TaxYearAllowances.IsaAssetPaidIn(linked, IsaIds, lines, 1_000m, Year, TimeZoneInfo.Utc);

        // Assert
        await Assert.That(paidIn).IsEqualTo(1_700m);
    }

    [Test]
    public async Task IsaAssetPaidIn_LeavesOutWithdrawalsPendingOtherYearsAndMovesFromAnIsa()
    {
        // Arrange
        List<BankTransaction> linked =
        [
            Paid(Saver, 300m, new DateOnly(2026, 5, 1)),
            Paid(Saver, -50m, new DateOnly(2026, 5, 2), pending: true),
            Paid(Saver, -60m, new DateOnly(2026, 4, 5)),
            Paid(Isa, -70m, new DateOnly(2026, 5, 3))
        ];

        List<AllocationMonthLine> lines = [Line(80m, new DateOnly(2027, 4, 6))];

        // Act
        decimal paidIn = TaxYearAllowances.IsaAssetPaidIn(linked, IsaIds, lines, 0m, Year, TimeZoneInfo.Utc);

        // Assert
        await Assert.That(paidIn).IsEqualTo(0m);
    }

    private static Dictionary<Guid, decimal> IsaPaidIn(List<BankTransaction> transactions) =>
        TaxYearAllowances.IsaPaidIn(transactions, IsaIds, static x => x.AccountId, Year, TimeZoneInfo.Utc);

    private static Dictionary<Guid, decimal> InterestEarned(List<BankTransaction> transactions) =>
        TaxYearAllowances.InterestEarned(transactions, IsaIds, JointIds, static x => x.AccountId, Year,
            TimeZoneInfo.Utc);

    private static BankAccount Account(string name) =>
        new(UserId, Guid.NewGuid(), Guid.NewGuid().ToString(), "SAVINGS", name, "GBP");

    private static BankTransaction Paid(BankAccount account, decimal amount, DateOnly on, bool pending = false) =>
        Import(account, "CREDIT", amount, on, pending);

    private static BankTransaction Interest(BankAccount account, decimal amount, DateOnly on,
        bool pending = false) =>
        Import(account, "INTEREST", amount, on, pending);

    private static BankTransaction Import(BankAccount account, string category, decimal amount, DateOnly on,
        bool pending) =>
        BankTransaction.Import(account, new TransactionDetails(Guid.NewGuid().ToString(), "PAYMENT",
            amount < 0 ? TransactionType.Debit : TransactionType.Credit, category, amount, "GBP",
            on.ToDateTime(new TimeOnly(12, 0), DateTimeKind.Utc), pending, [], TransactionMetadata.None, false));

    private static AllocationMonthLine Line(decimal given, DateOnly doneOn) =>
        new(Guid.NewGuid(), AllocationLineKind.Elsewhere, "ISA top-up", AllocationDestination.OffFinTrack, null, given,
            null, AllocationLineProgress.ByHand, null, doneOn, false, Guid.NewGuid());
}
