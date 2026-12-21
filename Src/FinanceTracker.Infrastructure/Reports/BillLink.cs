namespace FinanceTracker.Infrastructure.Reports;

/// <summary>
/// Which bill a transaction pays and who the bank says it's to, for the inflation report.
/// </summary>
/// <param name="TransactionId">The transaction.</param>
/// <param name="IsDecided">Whether something has said which bill it pays, or that it pays none.</param>
/// <param name="BillId">The bill it pays, null for none.</param>
/// <param name="MerchantName">The merchant on a card payment, null when the bank didn't send one.</param>
/// <param name="CounterParty">The other party's name, null when the bank didn't send one.</param>
internal sealed record BillLink(
    Guid TransactionId,
    bool IsDecided,
    Guid? BillId,
    string? MerchantName,
    string? CounterParty);
