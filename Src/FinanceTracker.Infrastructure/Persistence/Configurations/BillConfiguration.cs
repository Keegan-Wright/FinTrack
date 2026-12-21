using FinanceTracker.Domain.Assets;
using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.SavingsGoals;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="Bill"/> to its table.
/// </summary>
internal sealed class BillConfiguration : AggregateRootConfiguration<Bill>
{
    /// <inheritdoc/>
    protected override void ConfigureAggregate(EntityTypeBuilder<Bill> builder)
    {
        builder.ToTable("Bills");
        builder.BelongsToHouseholdMember();

        builder.Property(x => x.Name).Encrypted();
        builder.Property(x => x.Payee).Encrypted();
        builder.Property(x => x.Source).Encrypted();
        builder.Property(x => x.PriceHistoryRebuilt).Encrypted();
        builder.Property(x => x.EndedByUser).Encrypted();
        builder.Property(x => x.Frequency).Encrypted();
        builder.Property(x => x.StartsOn).Encrypted();
        builder.Property(x => x.Anchor).Encrypted();
        builder.Property(x => x.EndedOn).Encrypted();
        builder.Property(x => x.TrialEndsOn).Encrypted();
        builder.Property(x => x.ContractEndsOn).Encrypted();
        builder.Ignore(x => x.HasEnded);
        builder.Ignore(x => x.ExpectedAmount);

        builder.ComplexJsonCollection(x => x.Amounts, amounts =>
        {
            amounts.Property(x => x.From).Encrypted();
            amounts.Property(x => x.Amount).Encrypted();
        });

        builder.ComplexJsonCollection(x => x.PriceChanges, changes =>
        {
            changes.Property(x => x.On).Encrypted();
            changes.Property(x => x.From).Encrypted();
            changes.Property(x => x.To).Encrypted();
            changes.Property(x => x.FromPastPayments).Encrypted();
        });

        // Outlives its goal, it just stops saving in one. Kept in the clear so the daily job can find the bills that
        // save
        builder.HasOne<SavingsGoal>()
            .WithMany()
            .HasForeignKey(x => x.SavingsGoalId)
            .OnDelete(DeleteBehavior.SetNull);

        // Outlives the asset it's a cost of, it just stops being one. Deleting the asset unlinks it first, so its
        // integrity tag is made again, this only backs that up
        builder.HasOne<Asset>()
            .WithMany()
            .HasForeignKey(x => x.AssetId)
            .OnDelete(DeleteBehavior.SetNull);

        // Goes with its account, like the account's transactions
        builder.HasOne<BankAccount>()
            .WithMany()
            .HasForeignKey(x => x.AccountId)
            .OnDelete(DeleteBehavior.Cascade);

        // One bill per standing order or direct debit, so a sync seeds each once
        builder.HasIndex(x => x.SourceId).IsUnique().HasFilter("\"SourceId\" IS NOT NULL");
    }
}
