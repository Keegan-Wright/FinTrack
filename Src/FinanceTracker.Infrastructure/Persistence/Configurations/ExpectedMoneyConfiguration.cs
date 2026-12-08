using FinanceTracker.Domain.MoneyOwed;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="ExpectedMoney"/> to its table.
/// </summary>
internal sealed class ExpectedMoneyConfiguration : AggregateRootConfiguration<ExpectedMoney>
{
    /// <inheritdoc/>
    protected override void ConfigureAggregate(EntityTypeBuilder<ExpectedMoney> builder)
    {
        builder.ToTable("ExpectedMoney");

        // What was paid, to whom, when and who owes it, encrypted like the transaction it's for. Each user's are few,
        // so they're read whole rather than queried by these
        builder.Property(x => x.Description).Encrypted();
        builder.Property(x => x.Paid).Encrypted();
        builder.Property(x => x.PaidOn).Encrypted();
        builder.Property(x => x.Amount).Encrypted();
        builder.Property(x => x.From).Encrypted();
        builder.Property(x => x.DueOn).Encrypted();
        builder.Property(x => x.BackOn).Encrypted();
        builder.HasIndex(x => x.TransactionId);
    }
}
