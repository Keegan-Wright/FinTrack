using FinanceTracker.Domain.Classifications;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;

namespace FinanceTracker.Tests.Unit.Domain.OpenBanking.Transactions;

[Category("Domain")]
public class BankTransactionTests
{
    private static readonly DateTime OccurredAt = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    [Test]
    public async Task BankTransaction_Import_TakesOwnershipFromAccountAndSetsDetails()
    {
        BankAccount account = BuildAccount();
        TransactionDetails details = Details("tx-1");

        BankTransaction transaction = BankTransaction.Import(account, details);

        using (Assert.Multiple())
        {
            await Assert.That(transaction.UserId).IsEqualTo(account.UserId);
            await Assert.That(transaction.AccountId).IsEqualTo(account.Id);
            await Assert.That(transaction.ExternalId).IsEqualTo("tx-1");
            await Assert.That(transaction.Description).IsEqualTo(details.Description);
            await Assert.That(transaction.Type).IsEqualTo(details.Type);
            await Assert.That(transaction.Category).IsEqualTo(details.Category);
            await Assert.That(transaction.Amount).IsEqualTo(details.Amount);
            await Assert.That(transaction.Currency).IsEqualTo(details.Currency);
            await Assert.That(transaction.OccurredAt).IsEqualTo(details.OccurredAt);
            await Assert.That(transaction.IsPending).IsEqualTo(details.IsPending);
            await Assert.That(transaction.ProviderClassifications).IsEquivalentTo(details.ProviderClassifications);
            await Assert.That(transaction.CustomClassificationIds.Count).IsEqualTo(0);
        }
    }

    [Test]
    public async Task BankTransaction_Import_DuplicateProviderClassifications_AreStoredOnce()
    {
        BankTransaction transaction = BankTransaction.Import(BuildAccount(),
            Details("tx-1") with { ProviderClassifications = ["Food", "Food", "Bills"] });

        await Assert.That(transaction.ProviderClassifications).IsEquivalentTo(["Food", "Bills"]);
    }

    [Test]
    public void BankTransaction_Import_NullAccount_Throws_ArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() =>
            BankTransaction.Import(null!, Details("tx-1")));
    }

    [Test]
    public void BankTransaction_Import_NullDetails_Throws_ArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() =>
            BankTransaction.Import(BuildAccount(), null!));
    }

    [Test]
    [Arguments("")]
    [Arguments(" ")]
    public void BankTransaction_Import_EmptyExternalId_Throws_ArgumentException(string externalId)
    {
        Assert.Throws<ArgumentException>(() =>
            BankTransaction.Import(BuildAccount(), Details(externalId)));
    }

    [Test]
    public async Task BankTransaction_UpdateFromSync_TheSameDetails_ReportsNoChange()
    {
        BankTransaction transaction = BankTransaction.Import(BuildAccount(), Details("tx-1"));

        bool changed = transaction.UpdateFromSync(Details("tx-1"));

        await Assert.That(changed).IsFalse();
    }

    [Test]
    public async Task BankTransaction_UpdateFromSync_AnythingDifferent_ReportsAChange()
    {
        BankTransaction transaction = BankTransaction.Import(BuildAccount(), Details("tx-1") with { IsPending = true });

        using (Assert.Multiple())
        {
            await Assert.That(transaction.UpdateFromSync(Details("tx-1"))).IsTrue();
            await Assert.That(transaction.UpdateFromSync(Details("tx-1") with { Description = "Renamed" })).IsTrue();

            await Assert.That(transaction.UpdateFromSync(Details("tx-1") with { ProviderClassifications = ["Drink"] }))
                .IsTrue();

            await Assert.That(transaction.UpdateFromSync(
                    Details("tx-1") with { Metadata = TransactionMetadata.None with { MerchantName = "Cafe" } }))
                .IsTrue();
        }
    }

    [Test]
    public async Task BankTransaction_UpdateFromSync_ReplacesDetails()
    {
        BankTransaction transaction = BankTransaction.Import(BuildAccount(), Details("tx-1") with
        {
            IsPending = true, ProviderClassifications = ["Old"]
        });

        TransactionDetails updated = new("tx-1", "Updated", TransactionType.Credit, "CREDIT", 99m, "EUR",
            OccurredAt.AddDays(1), false, ["New"], TransactionMetadata.None, true);

        transaction.UpdateFromSync(updated);

        using (Assert.Multiple())
        {
            await Assert.That(transaction.Description).IsEqualTo("Updated");
            await Assert.That(transaction.Type).IsEqualTo(TransactionType.Credit);
            await Assert.That(transaction.Category).IsEqualTo("CREDIT");
            await Assert.That(transaction.Amount).IsEqualTo(99m);
            await Assert.That(transaction.Currency).IsEqualTo("EUR");
            await Assert.That(transaction.OccurredAt).IsEqualTo(OccurredAt.AddDays(1));
            await Assert.That(transaction.IsPending).IsFalse();
            await Assert.That(transaction.ProviderClassifications).IsEquivalentTo(["New"]);
        }
    }

    [Test]
    public void BankTransaction_UpdateFromSync_DifferentTransaction_Throws_InvalidOperationException()
    {
        BankTransaction transaction = BankTransaction.Import(BuildAccount(), Details("tx-1"));

        Assert.Throws<InvalidOperationException>(() =>
            transaction.UpdateFromSync(Details("tx-2")));
    }

    [Test]
    public void BankTransaction_UpdateFromSync_Null_Throws_ArgumentNullException()
    {
        BankTransaction transaction = BankTransaction.Import(BuildAccount(), Details("tx-1"));

        Assert.Throws<ArgumentNullException>(() =>
            transaction.UpdateFromSync(null!));
    }

    [Test]
    public async Task BankTransaction_UpdateFromSync_KeepsCustomClassifications()
    {
        BankAccount account = BuildAccount();
        BankTransaction transaction = BankTransaction.Import(account, Details("tx-1"));
        CustomClassification classification = new(account.UserId, "Holiday");
        transaction.Classify(classification, transaction.UserId);

        transaction.UpdateFromSync(Details("tx-1"));

        await Assert.That(transaction.CustomClassificationIds).IsEquivalentTo([classification.Id]);
    }

    [Test]
    public async Task BankTransaction_Classify_AddsClassificationOnce()
    {
        BankAccount account = BuildAccount();
        BankTransaction transaction = BankTransaction.Import(account, Details("tx-1"));
        CustomClassification classification = new(account.UserId, "Holiday");

        transaction.Classify(classification, transaction.UserId);
        transaction.Classify(classification, transaction.UserId);

        await Assert.That(transaction.CustomClassificationIds).IsEquivalentTo([classification.Id]);
    }

    [Test]
    public void BankTransaction_Classify_AnotherUsersClassification_Throws_InvalidOperationException()
    {
        BankTransaction transaction = BankTransaction.Import(BuildAccount(), Details("tx-1"));
        CustomClassification classification = new(Guid.NewGuid(), "Holiday");

        Assert.Throws<InvalidOperationException>(() =>
            transaction.Classify(classification, transaction.UserId));
    }

    [Test]
    public async Task BankTransaction_Classify_AnotherUsersClassificationSharedWithThem_IsAdded()
    {
        BankTransaction transaction = BankTransaction.Import(BuildAccount(), Details("tx-1"));
        CustomClassification classification = new(Guid.NewGuid(), "Holiday");

        transaction.Classify(classification, transaction.UserId, [classification.Id]);

        await Assert.That(transaction.CustomClassificationIds).IsEquivalentTo([classification.Id]);
    }

    [Test]
    public void BankTransaction_Classify_Null_Throws_ArgumentNullException()
    {
        BankTransaction transaction = BankTransaction.Import(BuildAccount(), Details("tx-1"));

        Assert.Throws<ArgumentNullException>(() =>
            transaction.Classify(null!, transaction.UserId));
    }

    [Test]
    public async Task BankTransaction_Unclassify_RemovesOnlyThatClassification()
    {
        BankAccount account = BuildAccount();
        BankTransaction transaction = BankTransaction.Import(account, Details("tx-1"));
        CustomClassification holiday = new(account.UserId, "Holiday");
        CustomClassification food = new(account.UserId, "Food");
        transaction.Classify(holiday, transaction.UserId);
        transaction.Classify(food, transaction.UserId);

        transaction.Unclassify(holiday.Id);

        await Assert.That(transaction.CustomClassificationIds).IsEquivalentTo([food.Id]);
    }

    [Test]
    public async Task BankTransaction_Unclassify_NotApplied_DoesNothing()
    {
        BankTransaction transaction = BankTransaction.Import(BuildAccount(), Details("tx-1"));

        transaction.Unclassify(Guid.NewGuid());

        await Assert.That(transaction.CustomClassificationIds.Count).IsEqualTo(0);
    }

    [Test]
    public async Task BankTransaction_UpdateFromSync_ReplacesMetadata()
    {
        BankTransaction transaction = BankTransaction.Import(BuildAccount(), Details("tx-1"));
        TransactionMetadata metadata = new("123456 12345678", "TFR", null, null, null);

        transaction.UpdateFromSync(Details("tx-1") with { Metadata = metadata });

        await Assert.That(transaction.Metadata).IsEqualTo(metadata);
    }

    [Test]
    public async Task BankTransaction_Import_SetsMetadata()
    {
        TransactionMetadata metadata = new(null, "mastercard", "Coffee Co", null, null);

        BankTransaction transaction =
            BankTransaction.Import(BuildAccount(), Details("tx-1") with { Metadata = metadata });

        await Assert.That(transaction.Metadata).IsEqualTo(metadata);
    }

    private static BankAccount BuildAccount() =>
        new(Guid.NewGuid(), Guid.NewGuid(), "acc-1", "TRANSACTION", "Main", "GBP");

    private static TransactionDetails Details(string externalId) =>
        new(externalId, "Coffee", TransactionType.Debit, "PURCHASE", -3.5m, "GBP", OccurredAt, false, ["Food"],
            TransactionMetadata.None, false);
}
