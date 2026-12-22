using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.Imports;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;

namespace FinanceTracker.Tests.Unit.Domain.Imports;

[Category("Domain")]
public class TransactionImportTests
{
    private static readonly DateOnly Day = new(2026, 12, 3);

    [Test]
    public async Task Record_ForAnAccount_IsTheAccountOwners()
    {
        // Arrange
        BankAccount account = Account();

        // Act
        TransactionImport import = TransactionImport.Record(account, "  statement.csv ", Day, Day.AddDays(2), 3,
            "{}");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That((import.UserId, import.AccountId)).IsEqualTo((account.UserId, account.Id));
            await Assert.That(import.FileName).IsEqualTo("statement.csv");
            await Assert.That((import.From, import.To, import.TransactionCount)).IsEqualTo((Day, Day.AddDays(2), 3));
        }
    }

    [Test]
    public async Task Record_ALongFileName_KeepsItsExtension()
    {
        // Act
        TransactionImport import = TransactionImport.Record(Account(), new string('a', 300) + ".csv", Day, Day, 1,
            null);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(import.FileName.Length).IsEqualTo(TransactionImport.MaxFileNameLength);
            await Assert.That(import.FileName).EndsWith(".csv");
        }
    }

    [Test]
    [Arguments(0, 0, "There's nothing new to import.")]
    [Arguments(1, -1, "The last day can't be before the first.")]
    public async Task Record_NothingOrDaysTheWrongWayRound_IsRefused(int count, int daysToLast, string message)
    {
        // Act
        void Record() => TransactionImport.Record(Account(), "a.csv", Day, Day.AddDays(daysToLast), count, null);

        // Assert
        await Assert.That(Record).Throws<DomainRuleException>().WithMessage(message);
    }

    [Test]
    public async Task FromImport_IsSettledOnTheDayWhereTheUserIs()
    {
        // Arrange, midnight in London in summer is 23:00 UTC the day before
        BankAccount account = Account();
        TransactionImport import = TransactionImport.Record(account, "a.csv", Day, Day, 1, null);
        TimeZoneInfo london = TimeZoneInfo.FindSystemTimeZoneById("Europe/London");
        DateOnly summer = new(2026, 7, 1);

        // Act
        BankTransaction transaction = BankTransaction.FromImport(account, import, "import:abc", summer,
            "COFFEE SHOP", -3.50m, "REF1", london);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(transaction.ImportId).IsEqualTo(import.Id);
            await Assert.That(transaction.ExternalId).IsEqualTo("import:abc");
            await Assert.That(transaction.OccurredAt).IsEqualTo(new DateTime(2026, 6, 30, 23, 0, 0, DateTimeKind.Utc));
            await Assert.That(transaction.OccurredAt.LocalDayIn(london)).IsEqualTo(summer);
            await Assert.That((transaction.Type, transaction.IsPending)).IsEqualTo((TransactionType.Debit, false));

            await Assert.That((transaction.Currency, transaction.Metadata.ProviderReference)).IsEqualTo(("GBP",
                "REF1"));
        }
    }

    [Test]
    public async Task FromImport_AnotherAccountsImport_IsRefused()
    {
        // Arrange
        TransactionImport import = TransactionImport.Record(Account(), "a.csv", Day, Day, 1, null);

        // Act
        void FromImport() => BankTransaction.FromImport(Account(), import, "import:abc", Day, "COFFEE SHOP", -3.50m,
            null, TimeZoneInfo.Utc);

        // Assert
        await Assert.That(FromImport).Throws<ArgumentException>();
    }

    private static BankAccount Account() =>
        new(Guid.NewGuid(), Guid.NewGuid(), "acc-1", "TRANSACTION", "Current", "GBP");
}
