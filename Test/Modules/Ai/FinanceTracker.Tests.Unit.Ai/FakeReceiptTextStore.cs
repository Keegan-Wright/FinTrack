using FinanceTracker.Infrastructure.Common.Documents;

namespace FinanceTracker.Tests.Unit.Ai;

/// <summary>
/// Receipts a test adds, with what's saved of them.
/// </summary>
public sealed class FakeReceiptTextStore : IReceiptTextStore
{
    private readonly List<(UnreadReceipt Receipt, byte[] Content)> _unread = [];

    /// <summary>
    /// The text saved for each receipt read, null when it had none.
    /// </summary>
    public Dictionary<Guid, string?> Saved { get; } = [];

    public Guid Add(string contentType, byte[] content)
    {
        UnreadReceipt receipt = new(Guid.NewGuid(), contentType);
        _unread.Add((receipt, content));

        return receipt.Id;
    }

    public Task<List<UnreadReceipt>> GetUnreadReceiptsAsync(CancellationToken cancellationToken) =>
        Task.FromResult(_unread.Where(x => !Saved.ContainsKey(x.Receipt.Id)).Select(static x => x.Receipt).ToList());

    public Task<byte[]?> ReadFileAsync(Guid documentId, CancellationToken cancellationToken) =>
        Task.FromResult<byte[]?>(_unread.Find(x => x.Receipt.Id == documentId && !Saved.ContainsKey(documentId))
            .Content);

    public Task SaveTextAsync(Guid documentId, string? text, CancellationToken cancellationToken)
    {
        Saved[documentId] = string.IsNullOrWhiteSpace(text) ? null : text.Trim();

        return Task.CompletedTask;
    }
}
