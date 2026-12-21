using FinanceTracker.Domain.Documents;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Common.Documents;
using FinanceTracker.Infrastructure.Common.Encryption;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.Documents;

/// <inheritdoc cref="IReceiptTextStore"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IReceiptTextStore>]
public sealed class ReceiptTextStore : ServiceBase<ReceiptTextStore>, IReceiptTextStore
{
    private readonly IAccountScope _accountScope;
    private readonly IFileEncryptionService _fileEncryptionService;
    private readonly IDocumentFileStore _documentFileStore;
    private readonly TimeProvider _timeProvider;

    /// <param name="currentUser">Who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="accountScope">Which accounts the user can see.</param>
    /// <param name="fileEncryptionService">Decrypts the files.</param>
    /// <param name="documentFileStore">Keeps the files.</param>
    /// <param name="timeProvider">The clock, for when the text was read.</param>
    public ReceiptTextStore(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<ReceiptTextStore> logger,
        IAccountScope accountScope, IFileEncryptionService fileEncryptionService, IDocumentFileStore documentFileStore,
        TimeProvider timeProvider)
        : base(currentUser, financeTrackerContextFactory, logger)
    {
        _accountScope = accountScope;
        _fileEncryptionService = fileEncryptionService;
        _documentFileStore = documentFileStore;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public async Task<List<UnreadReceipt>> GetUnreadReceiptsAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // The kind is encrypted, so only whether the text has been read can be asked of the database
        IQueryable<Document> unreadInView = await UnreadInViewAsync(context, cancellationToken);
        List<Document> unread = await unreadInView.AsNoTracking().ToListAsync(cancellationToken);

        return unread.Where(static x => x.IsUnreadReceipt)
            .OrderBy(static x => x.Created)
            .Select(static x => new UnreadReceipt(x.Id, DocumentFiles.ContentType(x.FileType)))
            .ToList();
    }

    /// <inheritdoc/>
    public async Task<byte[]?> ReadFileAsync(Guid documentId, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        Document? document = await FindUnreadAsync(context, documentId, cancellationToken);

        if (document is null)
        {
            return null;
        }

        byte[] stored = await _documentFileStore.ReadAsync(document.Id, cancellationToken);

        return _fileEncryptionService.Decrypt(stored, document.Id);
    }

    /// <inheritdoc/>
    public async Task SaveTextAsync(Guid documentId, string? text, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        Document? document = await FindUnreadAsync(context, documentId, cancellationToken);

        if (document is null)
        {
            return;
        }

        document.ReadText(text, _timeProvider.GetUtcNow().UtcDateTime);
        await context.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// The unread receipt with <paramref name="documentId"/>, tracked for changing, null when there's no such one.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="documentId">The receipt.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<Document?> FindUnreadAsync(FinanceTrackerContext context, Guid documentId,
        CancellationToken cancellationToken)
    {
        IQueryable<Document> unreadInView = await UnreadInViewAsync(context, cancellationToken);
        Document? document = await unreadInView.SingleOrDefaultAsync(x => x.Id == documentId, cancellationToken);

        if (document is not { IsUnreadReceipt: true })
        {
            return null;
        }

        return document;
    }

    /// <summary>
    /// The documents the user added whose text hasn't been read, on transactions they still see.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<IQueryable<Document>> UnreadInViewAsync(FinanceTrackerContext context,
        CancellationToken cancellationToken)
    {
        AccountsInView view = await _accountScope.ResolveAllAsync(context, cancellationToken);
        IQueryable<BankTransaction> transactions = context.BankTransactions.InView(view);

        return context.Documents
            .Where(x => x.UserId == UserId && x.TextReadAt == null)
            .Where(x => transactions.Any(t => t.Id == x.TransactionId));
    }
}
