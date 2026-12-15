using FinanceTracker.Domain.SavingsGoals;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="SavingsGoal"/> to its table.
/// </summary>
internal sealed class SavingsGoalConfiguration : AggregateRootConfiguration<SavingsGoal>
{
    /// <inheritdoc/>
    protected override void ConfigureAggregate(EntityTypeBuilder<SavingsGoal> builder)
    {
        builder.ToTable("SavingsGoals");
        builder.BelongsToHouseholdMember();

        builder.Property(x => x.Name).Encrypted();
        builder.Property(x => x.Saved).Encrypted();
        builder.Property(x => x.MonthlyContribution).Encrypted();
        builder.Property(x => x.Target).Encrypted();
        builder.Property(x => x.TargetDate).Encrypted();

        // Where the saved amount comes from. The account and tags are ids, like a budget's, the day is encrypted with
        // the amounts
        builder.Property(x => x.Source).Encrypted();
        builder.Property(x => x.TrackedFrom).Encrypted();

        builder.Property(x => x.Direction).Encrypted();
        builder.PrimitiveCollection(x => x.TagIds).HasField("_tagIds");
        builder.Ignore(x => x.CoversNothing);

        // One goal per name for each user in any case, see NameCheck
        string nameKey = builder.HasNameBlindIndex(x => x.Name);
        builder.HasIndex(nameof(SavingsGoal.UserId), nameKey).IsUnique();

        // One goal per account, so its balance isn't counted twice
        builder.HasIndex(x => x.AccountId).IsUnique().HasFilter("\"AccountId\" IS NOT NULL");
    }
}
