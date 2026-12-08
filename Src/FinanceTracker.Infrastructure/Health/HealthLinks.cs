namespace FinanceTracker.Infrastructure.Health;

/// <summary>
/// What the health figures need to know beyond each transaction itself.
/// </summary>
/// <param name="SavingsAccountIds">The accounts in view that count as savings.</param>
/// <param name="BillPaymentIds">The transactions that pay a bill.</param>
/// <param name="DebtPaymentIds">The transactions that pay a debt.</param>
internal sealed record HealthLinks(
    IReadOnlySet<Guid> SavingsAccountIds,
    IReadOnlySet<Guid> BillPaymentIds,
    IReadOnlySet<Guid> DebtPaymentIds);
