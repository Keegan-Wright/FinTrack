using FinanceTracker.Domain.Assets;
using FinanceTracker.Domain.Debts;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="Debt"/> to its table.
/// </summary>
internal sealed class DebtConfiguration : AggregateRootConfiguration<Debt>
{
    /// <inheritdoc/>
    protected override void ConfigureAggregate(EntityTypeBuilder<Debt> builder)
    {
        builder.ToTable("Debts");
        builder.BelongsToHouseholdMember();

        builder.Property(x => x.IsMortgage).Encrypted();

        builder.Property(x => x.Name).Encrypted();
        builder.Property(x => x.Lender).Encrypted();
        builder.Property(x => x.StartingBalance).Encrypted();
        builder.Property(x => x.StartedOn).Encrypted();
        builder.Property(x => x.InterestRate).Encrypted();
        builder.Property(x => x.MonthlyPayment).Encrypted();
        builder.Property(x => x.PayOffGoal).Encrypted();
        builder.Property(x => x.DealEndsOn).Encrypted();

        // One debt per name for each user in any case, paid off or not, see NameCheck
        string nameKey = builder.HasNameBlindIndex(x => x.Name);
        builder.HasIndex(nameof(Debt.UserId), nameKey).IsUnique();

        // Outlives its account, working out what's owed from its payments again
        builder.HasOne<BankAccount>()
            .WithMany()
            .HasForeignKey(x => x.AccountId)
            .OnDelete(DeleteBehavior.SetNull);

        // A mortgage outlives the property it's on, just without its loan to value. Deleting the asset unlinks it
        // first, so its integrity tag is made again, this only backs that up
        builder.HasOne<Asset>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
