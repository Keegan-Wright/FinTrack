namespace FinanceTracker.Infrastructure.Common.Documents;

/// <summary>
/// A receipt whose text hasn't been read yet.
/// </summary>
/// <param name="Id">The document's id.</param>
/// <param name="ContentType">Its file's media type, e.g. <c>image/jpeg</c> or <c>application/pdf</c>.</param>
public sealed record UnreadReceipt(Guid Id, string ContentType);
