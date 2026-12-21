using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.Documents;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Renewals;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Common.Encryption;
using FinanceTracker.Infrastructure.Renewals;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Infrastructure.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ChangeDocumentKind = FinanceTracker.Contracts.Documents.ChangeDocumentKind;
using DocumentedTransaction = FinanceTracker.Contracts.Documents.DocumentedTransaction;
using DocumentContract = FinanceTracker.Contracts.Documents.Document;
using DocumentKindContract = FinanceTracker.Contracts.Documents.DocumentKind;

namespace FinanceTracker.Infrastructure.Documents;

/// <inheritdoc cref="IDocumentsService"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IDocumentsService>]
public sealed class DocumentsService : ServiceBase<DocumentsService>, IDocumentsService
{
    private readonly IAccountScope _accountScope;
    private readonly IFileEncryptionService _fileEncryptionService;
    private readonly IDocumentFileStore _documentFileStore;
    private readonly TimeProvider _timeProvider;

    /// <param name="currentUser">The signed in user.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="accountScope">Which accounts the user can see and change.</param>
    /// <param name="fileEncryptionService">Encrypts the files.</param>
    /// <param name="documentFileStore">Keeps the files.</param>
    /// <param name="timeProvider">The clock, for the user's time zone.</param>
    public DocumentsService(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<DocumentsService> logger,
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
    public async Task<List<DocumentContract>> GetDocumentsAsync(Guid transactionId, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        AccountsInView view = await _accountScope.ResolveAllAsync(context, cancellationToken);

        BankTransaction transaction = await context.BankTransactions.InView(view).AsNoTracking()
            .SingleOrNotFoundAsync(x => x.Id == transactionId, "transaction", cancellationToken);

        List<Document> documents = await context.Documents.AsNoTracking()
            .Where(x => x.TransactionId == transactionId)
            .ToListAsync(cancellationToken);

        bool canChange = await CanChangeTransactionAsync(context, transaction.Id, cancellationToken);

        Dictionary<Guid, string> names = await AddedByNamesAsync(context, documents, cancellationToken);

        return documents.OrderBy(static x => x.Created)
            .Select(x => ToContract(x, names, canChange))
            .ToList();
    }

    /// <inheritdoc/>
    public async Task<List<DocumentedTransaction>> GetDocumentedTransactionsAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // Everyone or just theirs, as the user chose for the money views
        AccountsInView view = await _accountScope.ResolveAsync(context, cancellationToken);

        // The dates are encrypted, so only whether they're set can be asked of the database
        List<BankTransaction> transactions = await context.BankTransactions.InView(view).AsNoTracking()
            .Where(x => x.ReturnBy != null || x.WarrantyUntil != null ||
                        context.Documents.Any(d => d.TransactionId == x.Id))
            .ToListAsync(cancellationToken);

        if (transactions.Count == 0)
        {
            return [];
        }

        List<Guid> ids = transactions.Select(static x => x.Id).ToList();

        List<Document> documents = await context.Documents.AsNoTracking()
            .Where(x => x.TransactionId != null && ids.Contains(x.TransactionId.Value))
            .ToListAsync(cancellationToken);

        AccountsInView changeable = await _accountScope.ResolveChangeableAsync(context, cancellationToken);

        HashSet<Guid> changeableIds = (await context.BankTransactions.ChangeableIn(changeable)
                .Where(x => ids.Contains(x.Id))
                .Select(static x => x.Id)
                .ToListAsync(cancellationToken))
            .ToHashSet();

        Dictionary<Guid, string> names = await AddedByNamesAsync(context, documents, cancellationToken);

        TransactionMapper mapper = await TransactionMapper.LoadAsync(context, view, transactions,
            _timeProvider.LocalTimeZone, cancellationToken);

        ILookup<Guid, Document> byTransaction = documents.ToLookup(static x => x.TransactionId!.Value);

        return transactions.OrderByDescending(static x => x.OccurredAt)
            .Select(x => new DocumentedTransaction
            {
                Transaction = mapper.ToContract(x),
                Documents = byTransaction[x.Id].OrderBy(static y => y.Created)
                    .Select(y => ToContract(y, names, changeableIds.Contains(x.Id)))
                    .ToList()
            })
            .ToList();
    }

    /// <inheritdoc/>
    public async Task<DocumentContract> AddDocumentAsync(Guid transactionId, DocumentKindContract kind,
        string fileName, Stream content,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);

        byte[] bytes = await content.ReadUpToAsync(FileUploads.MaxSize, FileUploads.TooBig, cancellationToken);

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        AccountsInView changeable = await _accountScope.ResolveChangeableAsync(context, cancellationToken);

        BankTransaction transaction = await context.BankTransactions.ChangeableIn(changeable)
            .SingleOrNotFoundAsync(x => x.Id == transactionId, "transaction", cancellationToken);


        int documentsAlready = await context.Documents.CountAsync(x => x.TransactionId == transactionId,
            cancellationToken);

        Document document = Document.Attach(UserId, transaction, documentsAlready, (DocumentKind)kind, fileName,
            bytes);

        // The file first, so a document is never saved without one. Taken away again when the document isn't saved
        await _documentFileStore.WriteAsync(document.Id, _fileEncryptionService.Encrypt(bytes, document.Id),
            cancellationToken);
        try
        {
            context.Documents.Add(document);
            context.RecordSharedChange(UserId, transaction, SharedThing.Transaction, SharedChange.Changed);
            await context.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            _documentFileStore.Delete(document.Id);
            throw;
        }

        Logger.LogChanged(UserId, "added a document to", "transaction", transactionId);
        return ToContract(document, [], canDelete: true);
    }

    /// <inheritdoc/>
    public async Task<List<DocumentContract>> GetRenewalDocumentsAsync(Guid renewalId,
        CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        VisibleItem<Renewal> renewal = await SharedRenewals.VisibleAsync(context, UserId, renewalId,
            mustChange: false, cancellationToken);

        List<Document> documents = await context.Documents.AsNoTracking()
            .Where(x => x.RenewalId == renewalId)
            .ToListAsync(cancellationToken);

        Dictionary<Guid, string> names = await AddedByNamesAsync(context, documents, cancellationToken);

        return documents.OrderBy(static x => x.Created)
            .Select(x => ToContract(x, names, renewal.CanChange))
            .ToList();
    }

    /// <inheritdoc/>
    public async Task<DocumentContract> AddRenewalDocumentAsync(Guid renewalId, DocumentKindContract kind,
        string fileName, Stream content, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);

        byte[] bytes = await content.ReadUpToAsync(FileUploads.MaxSize, FileUploads.TooBig, cancellationToken);

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        await SharedRenewals.VisibleAsync(context, UserId, renewalId, mustChange: true, cancellationToken);
        Renewal renewal = await context.Renewals.SingleAsync(x => x.Id == renewalId, cancellationToken);

        int documentsAlready = await context.Documents.CountAsync(x => x.RenewalId == renewalId,
            cancellationToken);

        Document document = Document.Attach(UserId, renewal, documentsAlready, (DocumentKind)kind, fileName, bytes);

        // The file first, so a document is never saved without one. Taken away again when the document isn't saved
        await _documentFileStore.WriteAsync(document.Id, _fileEncryptionService.Encrypt(bytes, document.Id),
            cancellationToken);

        try
        {
            context.Documents.Add(document);
            context.RecordSharedChange(UserId, renewal, SharedThing.Renewal, SharedChange.Changed);
            await context.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            _documentFileStore.Delete(document.Id);
            throw;
        }

        Logger.LogChanged(UserId, "added a document to", "renewal", renewalId);

        return ToContract(document, [], canDelete: true);
    }

    /// <inheritdoc/>
    public async Task<DocumentContract> GetDocumentAsync(Guid documentId, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        Document document = await FindInViewAsync(context, documentId, cancellationToken);
        bool canChange = await CanChangeAsync(context, document, cancellationToken);
        Dictionary<Guid, string> names = await AddedByNamesAsync(context, [document], cancellationToken);
        return ToContract(document, names, canChange);
    }

    /// <inheritdoc/>
    public async Task WriteDocumentFileAsync(Guid documentId, Stream destination, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(destination);

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        Document document = await FindInViewAsync(context, documentId, cancellationToken);
        byte[] stored = await _documentFileStore.ReadAsync(document.Id, cancellationToken);
        byte[] content = _fileEncryptionService.Decrypt(stored, document.Id);
        await destination.WriteAsync(content, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task DeleteDocumentAsync(Guid documentId, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        Document document = await FindChangeableAsync(context, documentId, cancellationToken);

        context.Documents.Remove(document);
        await RecordChangeAsync(context, document, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);

        // After the document's gone, so a file is never missing for a document still there
        _documentFileStore.Delete(document.Id);
        LogChanged("deleted a document from", document);
    }

    /// <inheritdoc/>
    public async Task<DocumentContract> ChangeDocumentKindAsync(Guid documentId, ChangeDocumentKind request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        Document document = await FindChangeableAsync(context, documentId, cancellationToken);

        if (document.ChangeKind((DocumentKind)request.Kind))
        {
            await RecordChangeAsync(context, document, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            LogChanged("changed what a document is on", document);
        }

        Dictionary<Guid, string> names = await AddedByNamesAsync(context, [document], cancellationToken);
        return ToContract(document, names, canDelete: true);
    }

    /// <summary>
    /// The document with <paramref name="documentId"/>, tracked for changing, when the user can change its
    /// transaction or its renewal.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="documentId">The document.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NotFoundException">The user can't change a transaction or renewal with such a document.
    /// </exception>
    private async Task<Document> FindChangeableAsync(FinanceTrackerContext context, Guid documentId,
        CancellationToken cancellationToken)
    {
        AccountsInView changeable = await _accountScope.ResolveChangeableAsync(context, cancellationToken);
        IQueryable<BankTransaction> transactions = context.BankTransactions.ChangeableIn(changeable);
        List<Guid> renewalIds = await RenewalIdsAsync(context, mustChange: true, cancellationToken);

        return await context.Documents
            .Where(x => transactions.Any(t => t.Id == x.TransactionId) ||
                        (x.RenewalId != null && renewalIds.Contains(x.RenewalId.Value)))
            .SingleOrNotFoundAsync(x => x.Id == documentId, "document", cancellationToken);
    }

    /// <summary>
    /// The document with <paramref name="documentId"/>, when its transaction or its renewal is one the user sees.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="documentId">The document.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NotFoundException">The user sees no such document.</exception>
    private async Task<Document> FindInViewAsync(FinanceTrackerContext context, Guid documentId,
        CancellationToken cancellationToken)
    {
        AccountsInView view = await _accountScope.ResolveAllAsync(context, cancellationToken);
        IQueryable<BankTransaction> transactions = context.BankTransactions.InView(view);
        List<Guid> renewalIds = await RenewalIdsAsync(context, mustChange: false, cancellationToken);

        return await context.Documents.AsNoTracking()
            .Where(x => transactions.Any(t => t.Id == x.TransactionId) ||
                        (x.RenewalId != null && renewalIds.Contains(x.RenewalId.Value)))
            .SingleOrNotFoundAsync(x => x.Id == documentId, "document", cancellationToken);
    }

    /// <summary>
    /// The renewals the user sees, or those they can change.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="mustChange">Whether only those they can change.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<Guid>> RenewalIdsAsync(FinanceTrackerContext context, bool mustChange,
        CancellationToken cancellationToken)
    {
        List<VisibleItem<Renewal>> renewals = await SharedRenewals.ForAsync(context, UserId, justMe: false,
            cancellationToken);

        return renewals.Where(x => !mustChange || x.CanChange)
            .Select(static x => x.Item.Id)
            .ToList();
    }

    /// <summary>
    /// Whether the user can change <paramref name="document"/>, as they can change its transaction or renewal.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="document">The document.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<bool> CanChangeAsync(FinanceTrackerContext context, Document document,
        CancellationToken cancellationToken)
    {
        if (document.TransactionId is { } transactionId)
        {
            return await CanChangeTransactionAsync(context, transactionId, cancellationToken);
        }

        List<Guid> renewalIds = await RenewalIdsAsync(context, mustChange: true, cancellationToken);

        return renewalIds.Contains(document.RenewalId!.Value);
    }

    /// <summary>
    /// Whether the user can change the transaction with <paramref name="transactionId"/>, and so its documents.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="transactionId">The transaction.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<bool> CanChangeTransactionAsync(FinanceTrackerContext context, Guid transactionId,
        CancellationToken cancellationToken)
    {
        AccountsInView changeable = await _accountScope.ResolveChangeableAsync(context, cancellationToken);

        return await context.BankTransactions.ChangeableIn(changeable)
            .AnyAsync(x => x.Id == transactionId, cancellationToken);
    }

    /// <summary>
    /// Notes that <paramref name="document"/>'s transaction or renewal changed, for whoever it's shared with.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="document">The document.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task RecordChangeAsync(FinanceTrackerContext context, Document document,
        CancellationToken cancellationToken)
    {
        if (document.TransactionId is { } transactionId)
        {
            BankTransaction transaction = await context.BankTransactions
                .SingleAsync(x => x.Id == transactionId, cancellationToken);

            context.RecordSharedChange(UserId, transaction, SharedThing.Transaction, SharedChange.Changed);

            return;
        }

        Renewal renewal = await context.Renewals.SingleAsync(x => x.Id == document.RenewalId, cancellationToken);
        context.RecordSharedChange(UserId, renewal, SharedThing.Renewal, SharedChange.Changed);
    }

    /// <summary>
    /// Logs a change to <paramref name="document"/>, against its transaction or renewal.
    /// </summary>
    /// <param name="action">What was done, e.g. deleted a document from.</param>
    /// <param name="document">The document.</param>
    private void LogChanged(string action, Document document)
    {
        if (document.TransactionId is { } transactionId)
        {
            Logger.LogChanged(UserId, action, "transaction", transactionId);

            return;
        }

        Logger.LogChanged(UserId, action, "renewal", document.RenewalId!.Value);
    }

    /// <summary>
    /// The names of whoever else added <paramref name="documents"/>, by user.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="documents">The documents.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<Dictionary<Guid, string>> AddedByNamesAsync(FinanceTrackerContext context,
        List<Document> documents, CancellationToken cancellationToken)
    {
        List<Guid> others = documents.Select(static x => x.UserId)
            .Where(x => x != UserId)
            .Distinct()
            .ToList();

        if (others.Count == 0)
        {
            return [];
        }

        return await SharedChosenItems.OwnerNamesAsync(context, others, cancellationToken);
    }

    /// <summary>
    /// <paramref name="document"/> as the API returns it.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="names">The names of whoever else added documents, by user.</param>
    /// <param name="canDelete">Whether the user can delete it.</param>
    private DocumentContract ToContract(Document document, Dictionary<Guid, string> names, bool canDelete)
    {
        string? addedBy = null;
        if (document.UserId != UserId)
        {
            addedBy = names.GetValueOrDefault(document.UserId);
        }

        return new DocumentContract
        {
            Id = document.Id,
            TransactionId = document.TransactionId,
            RenewalId = document.RenewalId,
            Kind = (DocumentKindContract)document.Kind,
            FileName = document.FileName,
            ContentType = DocumentFiles.ContentType(document.FileType),
            Size = document.Size,
            AddedAt = document.Created,
            AddedBy = addedBy,
            Text = document.Text,
            CanDelete = canDelete
        };
    }
}
