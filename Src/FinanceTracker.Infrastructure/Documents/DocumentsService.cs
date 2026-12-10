using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.Documents;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Common.Encryption;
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

        bool canChange = await CanChangeAsync(context, transaction.Id, cancellationToken);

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
            .Where(x => ids.Contains(x.TransactionId))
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

        ILookup<Guid, Document> byTransaction = documents.ToLookup(static x => x.TransactionId);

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
        byte[] bytes = await ReadUpToLimitAsync(content, cancellationToken);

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
    public async Task<DocumentContract> GetDocumentAsync(Guid documentId, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        Document document = await FindInViewAsync(context, documentId, cancellationToken);
        bool canChange = await CanChangeAsync(context, document.TransactionId, cancellationToken);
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

        (Document document, BankTransaction transaction) =
            await FindChangeableAsync(context, documentId, cancellationToken);

        context.Documents.Remove(document);
        context.RecordSharedChange(UserId, transaction, SharedThing.Transaction, SharedChange.Changed);
        await context.SaveChangesAsync(cancellationToken);

        // After the document's gone, so a file is never missing for a document still there
        _documentFileStore.Delete(document.Id);
        Logger.LogChanged(UserId, "deleted a document from", "transaction", transaction.Id);
    }

    /// <inheritdoc/>
    public async Task<DocumentContract> ChangeDocumentKindAsync(Guid documentId, ChangeDocumentKind request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        (Document document, BankTransaction transaction) =
            await FindChangeableAsync(context, documentId, cancellationToken);

        if (document.ChangeKind((DocumentKind)request.Kind))
        {
            context.RecordSharedChange(UserId, transaction, SharedThing.Transaction, SharedChange.Changed);
            await context.SaveChangesAsync(cancellationToken);
            Logger.LogChanged(UserId, "changed what a document is on", "transaction", transaction.Id);
        }

        Dictionary<Guid, string> names = await AddedByNamesAsync(context, [document], cancellationToken);
        return ToContract(document, names, canDelete: true);
    }

    /// <summary>
    /// The document with <paramref name="documentId"/> and its transaction, when the user can change it, tracked for
    /// changing.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="documentId">The document.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NotFoundException">The user can't change a transaction with such a document.</exception>
    private async Task<(Document Document, BankTransaction Transaction)> FindChangeableAsync(
        FinanceTrackerContext context, Guid documentId, CancellationToken cancellationToken)
    {
        AccountsInView changeable = await _accountScope.ResolveChangeableAsync(context, cancellationToken);
        IQueryable<BankTransaction> transactions = context.BankTransactions.ChangeableIn(changeable);
        Document document = await context.Documents
            .Where(x => transactions.Any(t => t.Id == x.TransactionId))
            .SingleOrNotFoundAsync(x => x.Id == documentId, "document", cancellationToken);
        BankTransaction transaction = await transactions.SingleAsync(x => x.Id == document.TransactionId,
            cancellationToken);
        return (document, transaction);
    }

    /// <summary>
    /// The document with <paramref name="documentId"/>, when its transaction is one the user sees.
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
        return await context.Documents.AsNoTracking()
            .Where(x => transactions.Any(t => t.Id == x.TransactionId))
            .SingleOrNotFoundAsync(x => x.Id == documentId, "document", cancellationToken);
    }

    /// <summary>
    /// Whether the user can change the transaction with <paramref name="transactionId"/>, and so its documents.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="transactionId">The transaction.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<bool> CanChangeAsync(FinanceTrackerContext context, Guid transactionId,
        CancellationToken cancellationToken)
    {
        AccountsInView changeable = await _accountScope.ResolveChangeableAsync(context, cancellationToken);
        return await context.BankTransactions.ChangeableIn(changeable)
            .AnyAsync(x => x.Id == transactionId, cancellationToken);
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
    /// The file's content, refused once it's past <see cref="DocumentFiles.MaxSize"/> rather than read whole first.
    /// </summary>
    /// <param name="content">The file's content.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="DomainRuleException">It's too big.</exception>
    private static async Task<byte[]> ReadUpToLimitAsync(Stream content, CancellationToken cancellationToken)
    {
        using MemoryStream buffer = new();
        byte[] chunk = new byte[81920];
        int read;

        while ((read = await content.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > DocumentFiles.MaxSize)
            {
                throw new DomainRuleException("A document can be up to 10 MB.");
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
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
