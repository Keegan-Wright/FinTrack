using FinanceTracker.Domain.SettleUp;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="DismissedSettlementPayment"/> to its table.
/// </summary>
internal sealed class DismissedSettlementPaymentConfiguration : AggregateRootConfiguration<DismissedSettlementPayment>
{
    /// <inheritdoc/>
    protected override void ConfigureAggregate(EntityTypeBuilder<DismissedSettlementPayment> builder)
    {
        builder.ToTable("DismissedSettlementPayments");
        builder.HasIndex(x => new { x.UserId, x.TransactionId }).IsUnique();
    }
}
