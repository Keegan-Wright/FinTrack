using FinanceTracker.Domain.Imports;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="BankTransaction"/> to its table.
/// </summary>
internal sealed class BankTransactionConfiguration : AggregateRootConfiguration<BankTransaction>
{
    /// <inheritdoc/>
    protected override void ConfigureAggregate(EntityTypeBuilder<BankTransaction> builder)
    {
        builder.ToTable("BankTransactions");
        builder.BelongsToHouseholdMember();

        builder.HasOne<BankAccount>()
            .WithMany()
            .HasForeignKey(x => x.AccountId)
            .OnDelete(DeleteBehavior.Cascade);

        // Gone with the import it came in with, when that's undone
        builder.HasOne<TransactionImport>()
            .WithMany()
            .HasForeignKey(x => x.ImportId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(x => x.ExternalId).Encrypted();
        builder.Property(x => x.Description).Encrypted();
        builder.Property(x => x.Type).Encrypted();
        builder.Property(x => x.Category).Encrypted();
        builder.Property(x => x.Amount).Encrypted();
        builder.Property(x => x.Currency).Encrypted();
        builder.Property(x => x.OccurredAt).Encrypted();

        builder.Property(x => x.ProviderClassifications).HasField("_providerClassifications").Encrypted();

        // Required so a transaction whose bank sent none of the fields still loads with empty metadata, not null
        builder.ComplexProperty(x => x.Metadata, metadata =>
        {
            metadata.Property(x => x.ProviderReference).HasColumnName("Meta_ProviderReference").Encrypted();
            metadata.Property(x => x.ProviderCategory).HasColumnName("Meta_ProviderCategory").Encrypted();
            metadata.Property(x => x.MerchantName).HasColumnName("Meta_MerchantName").Encrypted();
            metadata.Property(x => x.CounterPartyPreferredName).HasColumnName("Meta_CounterPartyPreferredName")
                .Encrypted();
            metadata.Property(x => x.DebtorAccountName).HasColumnName("Meta_DebtorAccountName").Encrypted();
        });

        // The decision isn't encrypted, like IsPending, so the transactions to review can be found and counted in the
        // database. Who decided it and why are
        builder.ComplexProperty(x => x.Transfer, transfer =>
        {
            transfer.IsAppDecision();
            transfer.Property(x => x.Decision).HasColumnName("Transfer_Decision").HasConversion<string>();
            transfer.Property(x => x.Source).HasColumnName("Transfer_Source").Encrypted();
            transfer.Property(x => x.Reason).HasColumnName("Transfer_Reason").Encrypted();
            transfer.Property(x => x.PartnerTransactionId).HasColumnName("Transfer_PartnerTransactionId");
            transfer.Property(x => x.PartnerAccountId).HasColumnName("Transfer_PartnerAccountId");
            transfer.Property(x => x.PartnerHouseholdMemberId).HasColumnName("Transfer_PartnerHouseholdMemberId");
            transfer.Property(x => x.DecidedAt).HasColumnName("Transfer_DecidedAt");
            transfer.Property(x => x.RuleId).HasColumnName("Transfer_RuleId");
        });

        builder.ComplexProperty(x => x.BillPayment, payment =>
        {
            payment.IsAppDecision();
            payment.Property(x => x.BillId).HasColumnName("BillPayment_BillId");
            payment.Property(x => x.Source).HasColumnName("BillPayment_Source").Encrypted();
            payment.Property(x => x.DecidedAt).HasColumnName("BillPayment_DecidedAt");
            payment.Property(x => x.RuleId).HasColumnName("BillPayment_RuleId");
        });

        // A bill's payments are loaded by its id
        builder.HasIndex(x => x.BillPayment!.BillId);

        builder.ComplexProperty(x => x.DebtPayment, payment =>
        {
            payment.IsAppDecision();
            payment.Property(x => x.DebtId).HasColumnName("DebtPayment_DebtId");
            payment.Property(x => x.Source).HasColumnName("DebtPayment_Source").Encrypted();
            payment.Property(x => x.DecidedAt).HasColumnName("DebtPayment_DecidedAt");
            payment.Property(x => x.RuleId).HasColumnName("DebtPayment_RuleId");
        });

        // A debt's payments are loaded by its id
        builder.HasIndex(x => x.DebtPayment!.DebtId);

        builder.ComplexProperty(x => x.AssetPayment, payment =>
        {
            payment.IsAppDecision();
            payment.Property(x => x.AssetId).HasColumnName("AssetPayment_AssetId");
            payment.Property(x => x.Source).HasColumnName("AssetPayment_Source").Encrypted();
            payment.Property(x => x.DecidedAt).HasColumnName("AssetPayment_DecidedAt");
            payment.Property(x => x.RuleId).HasColumnName("AssetPayment_RuleId");
            payment.Property(x => x.Kind).HasColumnName("AssetPayment_Kind").Encrypted();
        });

        // An asset's payments are loaded by its id
        builder.HasIndex(x => x.AssetPayment!.AssetId);

        string externalIdBlindIndex = builder.HasBlindIndex(x => x.ExternalId);
        builder.HasIndex(nameof(BankTransaction.AccountId), externalIdBlindIndex).IsUnique();

        // Date ranges are looked up by day, OccurredAt itself is encrypted
        string occurredDayBlindIndex = builder.HasDayBlindIndex(x => x.OccurredAt);
        builder.HasIndex(nameof(BankTransaction.UserId), occurredDayBlindIndex);

        builder.PrimitiveCollection(x => x.CustomClassificationIds).HasField("_customClassificationIds");

        // Only ids, which rule added which tag, read with the transaction and never queried on their own
        builder.ComplexJsonCollection(x => x.RuleTags, static ruleTags => ruleTags.IsAppDecision());

        // The bank's classifications the user or a rule hid.
        builder.ComplexJsonCollection(x => x.HiddenClassifications,
            hidden => hidden.IsAppDecision().Property(x => x.Classification).Encrypted());

        // Read with the transaction and never queried on their own, amounts and notes encrypted like the transaction's
        builder.ComplexJsonCollection(x => x.Splits, splits =>
        {
            splits.Property(x => x.Amount).Encrypted();
            splits.Property(x => x.Note).Encrypted();
        });

        builder.Ignore(x => x.IsSplit);

        // What the user writes about it, or a rule gives it
        builder.Property(x => x.Note).Encrypted();
        builder.Property(x => x.LabelledAsTransfer).Encrypted();
        builder.Property(x => x.NoteSetByUser).Encrypted();
        builder.Property(x => x.TagsSetByUser).Encrypted();
        builder.Property(x => x.InterestChosen).Encrypted();

        // What was bought, null when there's none, so those with dates are found without decrypting the rest
        builder.Property(x => x.ReturnBy).Encrypted();
        builder.Property(x => x.WarrantyUntil).Encrypted();
        builder.Ignore(x => x.IsInterest);
    }
}
