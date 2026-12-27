using System.Text.Json;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Imports;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.Documents;
using FinanceTracker.Domain.Imports;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Bills;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Common.Persistence;
using FinanceTracker.Infrastructure.Documents;
using FinanceTracker.Infrastructure.OpenBanking.Balances;
using FinanceTracker.Infrastructure.OpenBanking.Transfers;
using FinanceTracker.Infrastructure.PaydayAllocations;
using FinanceTracker.Infrastructure.PayPeriods;
using FinanceTracker.Infrastructure.Rules;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.Imports;

/// <inheritdoc cref="IImportsService"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IImportsService>]
public sealed partial class ImportsService : ServiceBase<ImportsService>, IImportsService
{
    private readonly IAccountScope _accountScope;
    private readonly TimeProvider _timeProvider;
    private readonly IRuleApplicationService _ruleApplicationService;
    private readonly ITransferMatchingService _transferMatchingService;
    private readonly IBillSyncService _billSyncService;
    private readonly IPaySyncService _paySyncService;
    private readonly IPaydayAllocationSyncService _paydayAllocationSyncService;
    private readonly IBalanceSnapshotService _balanceSnapshotService;
    private readonly IDocumentFileStore _documentFileStore;

    /// <param name="currentUser">The signed in user.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="accountScope">Which accounts are the user's own.</param>
    /// <param name="timeProvider">Where the user is, so a transaction falls on the day it was there.</param>
    /// <param name="ruleApplicationService">Applies the user's rules to what came in.</param>
    /// <param name="transferMatchingService">Pairs transfers among what came in or what's left.</param>
    /// <param name="billSyncService">Finds bills' payments.</param>
    /// <param name="paySyncService">Finds the user's pay.</param>
    /// <param name="paydayAllocationSyncService">Refreshes where pay goes.</param>
    /// <param name="balanceSnapshotService">Works out the account's balance history again.</param>
    /// <param name="documentFileStore">Holds the files of documents deleted with an undone import.</param>
    public ImportsService(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<ImportsService> logger,
        IAccountScope accountScope, TimeProvider timeProvider, IRuleApplicationService ruleApplicationService,
        ITransferMatchingService transferMatchingService, IBillSyncService billSyncService,
        IPaySyncService paySyncService, IPaydayAllocationSyncService paydayAllocationSyncService,
        IBalanceSnapshotService balanceSnapshotService, IDocumentFileStore documentFileStore)
        : base(currentUser, financeTrackerContextFactory, logger)
    {
        _accountScope = accountScope;
        _timeProvider = timeProvider;
        _ruleApplicationService = ruleApplicationService;
        _transferMatchingService = transferMatchingService;
        _billSyncService = billSyncService;
        _paySyncService = paySyncService;
        _paydayAllocationSyncService = paydayAllocationSyncService;
        _balanceSnapshotService = balanceSnapshotService;
        _documentFileStore = documentFileStore;
    }

    /// <inheritdoc/>
    public async Task<List<ImportAccount>> GetImportAccountsAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        List<BankAccount> accounts = await OwnAccountsAsync(context, cancellationToken);

        List<Guid> connectionIds = accounts.Select(static x => x.ConnectionId).Distinct().ToList();

        Dictionary<Guid, string> banks = await context.BankConnections.AsNoTracking()
            .Where(x => connectionIds.Contains(x.Id))
            .Select(static x => new { x.Id, x.Name })
            .ToDictionaryAsync(static x => x.Id, static x => x.Name, cancellationToken);

        // Names are encrypted, so they're sorted once decrypted
        return accounts
            .Select(x => new ImportAccount
            {
                Id = x.Id,
                Name = x.DisplayName,
                Bank = banks[x.ConnectionId],
                IsCard = x.Kind == BankAccountKind.Card
            })
            .OrderBy(static x => x.Bank, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(static x => x.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(static x => x.Id)
            .ToList();
    }

    /// <inheritdoc/>
    public async Task<ImportPreview> PreviewImportAsync(Guid accountId, string fileName, Stream content,
        ImportOptions? options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        BankAccount account = await OwnAccountAsync(context, accountId, cancellationToken);
        MatchedReading matched = await ReadAndMatchAsync(context, account, content, options, cancellationToken);

        return ToPreview(matched, account);
    }

    /// <inheritdoc/>
    public async Task<ImportResult> ImportAsync(Guid accountId, string fileName, Stream content,
        ImportOptions? options, bool includePossible, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);

        DateTime startedAt = _timeProvider.GetUtcNow().UtcDateTime;

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        BankAccount account = await OwnAccountAsync(context, accountId, cancellationToken);
        MatchedReading matched = await ReadAndMatchAsync(context, account, content, options, cancellationToken);
        List<ImportRow> rows = matched.Reading.Rows;

        List<int> chosen = Enumerable.Range(0, rows.Count)
            .Where(x => IsImported(rows[x], includePossible))
            .ToList();

        if (chosen.Count == 0)
        {
            throw new DomainRuleException("There's nothing new to import.");
        }

        DateOnly from = chosen.Min(x => rows[x].Date);
        DateOnly to = chosen.Max(x => rows[x].Date);

        TransactionImport import = TransactionImport.Record(account, fileName, from, to, chosen.Count,
            ReadAs(matched));

        context.TransactionImports.Add(import);

        TimeZoneInfo timeZone = _timeProvider.LocalTimeZone;

        foreach (int index in chosen)
        {
            ImportRow row = rows[index];

            context.BankTransactions.Add(BankTransaction.FromImport(account, import, matched.RowIds[index], row.Date,
                row.Description, row.Amount, row.Reference, timeZone));
        }

        await context.SaveChangesAsync(cancellationToken);

        int skipped = rows.Count - chosen.Count;
        Logger.LogImported(UserId, chosen.Count, account.Id, import.Id, skipped);

        await FollowUpAsync([account.Id], startedAt, [], cancellationToken);

        return new ImportResult { ImportId = import.Id, Added = chosen.Count, Skipped = skipped };
    }

    /// <inheritdoc/>
    public async Task<List<PastImport>> GetImportsAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        Dictionary<Guid, BankAccount> accounts = (await OwnAccountsAsync(context, cancellationToken))
            .ToDictionary(static x => x.Id);

        List<Guid> accountIds = accounts.Keys.ToList();

        List<TransactionImport> imports = await context.TransactionImports.OwnedBy(UserId).AsNoTracking()
            .Where(x => accountIds.Contains(x.AccountId))
            .ToListAsync(cancellationToken);

        if (imports.Count == 0)
        {
            return [];
        }

        Dictionary<Guid, int> changed = await ChangedCountsAsync(context, imports, cancellationToken);

        return imports
            .OrderByDescending(static x => x.Created)
            .Select(x => new PastImport
            {
                Id = x.Id,
                AccountId = x.AccountId,
                AccountName = accounts[x.AccountId].DisplayName,
                FileName = x.FileName,
                ImportedAt = x.Created,
                From = x.From,
                To = x.To,
                TransactionCount = x.TransactionCount,
                ChangedCount = changed.GetValueOrDefault(x.Id)
            })
            .ToList();
    }

    /// <inheritdoc/>
    public async Task UndoImportAsync(Guid importId, CancellationToken cancellationToken)
    {
        DateTime startedAt = _timeProvider.GetUtcNow().UtcDateTime;

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        TransactionImport import = await context.TransactionImports.OwnedBy(UserId)
            .SingleOrNotFoundAsync(x => x.Id == importId, "import", cancellationToken);

        List<BankTransaction> transactions = await context.BankTransactions.OwnedBy(UserId)
            .Where(x => x.ImportId == importId)
            .ToListAsync(cancellationToken);

        List<Guid> transactionIds = transactions.Select(static x => x.Id).ToList();
        HashSet<Guid> deleting = transactionIds.ToHashSet();

        // Their other halves stay, and are matched again once these are gone
        List<Guid> partners = transactions
            .Select(static x => x.Transfer?.PartnerTransactionId)
            .OfType<Guid>()
            .Where(x => !deleting.Contains(x))
            .Distinct()
            .ToList();

        List<Document> documents = await context.Documents
            .Where(x => x.TransactionId != null && transactionIds.Contains(x.TransactionId.Value))
            .ToListAsync(cancellationToken);

        context.Documents.RemoveRange(documents);
        context.BankTransactions.RemoveRange(transactions);
        context.TransactionImports.Remove(import);
        await context.SaveChangesAsync(cancellationToken);

        // Their files only once the rows are gone, so a failed save leaves nothing pointing at a missing file
        foreach (Document document in documents)
        {
            _documentFileStore.Delete(document.Id);
        }

        Logger.LogImportUndone(UserId, importId, transactions.Count, documents.Count);

        await FollowUpAsync([import.AccountId], startedAt, partners, cancellationToken);
    }

    /// <summary>
    /// Whether a row is imported, new, or possibly here when those are asked for.
    /// </summary>
    /// <param name="row">The row, matched.</param>
    /// <param name="includePossible">Whether those possibly here are imported.</param>
    private static bool IsImported(ImportRow row, bool includePossible)
    {
        if (row.Match is null)
        {
            return true;
        }

        return includePossible && row.Match.Kind == ImportMatchKind.Possible;
    }

    /// <summary>
    /// How many of each import's transactions the user has added to since, a note, tags, a split or a document.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="imports">The imports.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<Dictionary<Guid, int>> ChangedCountsAsync(FinanceTrackerContext context,
        List<TransactionImport> imports, CancellationToken cancellationToken)
    {
        List<Guid> importIds = imports.Select(static x => x.Id).ToList();

        List<BankTransaction> transactions = await context.BankTransactions.OwnedBy(UserId).AsNoTracking()
            .Where(x => x.ImportId != null && importIds.Contains(x.ImportId.Value))
            .ToListAsync(cancellationToken);

        List<Guid> transactionIds = transactions.Select(static x => x.Id).ToList();

        HashSet<Guid> withDocuments = (await context.Documents.AsNoTracking()
                .Where(x => x.TransactionId != null && transactionIds.Contains(x.TransactionId.Value))
                .Select(static x => x.TransactionId!.Value)
                .ToListAsync(cancellationToken))
            .ToHashSet();

        // The flags are encrypted, so they're read once loaded
        return transactions
            .Where(x => x.NoteSetByUser || x.TagsSetByUser || x.IsSplit || withDocuments.Contains(x.Id))
            .GroupBy(static x => x.ImportId!.Value)
            .ToDictionary(static x => x.Key, static x => x.Count());
    }

    /// <summary>
    /// Runs what a sync runs after bringing transactions in, in the same order, see <c>OpenBankingSyncJob</c>, then
    /// works out the accounts' balance history again. Not the notices, as history coming in isn't news. A step that
    /// fails is logged and the rest still run, as what was imported or undone is saved, and the next sync runs every
    /// step again.
    /// </summary>
    /// <param name="accountIds">The accounts imported into.</param>
    /// <param name="startedAt">When the import or undo started, in UTC.</param>
    /// <param name="partners">Transactions paired with ones just deleted, to match again.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task FollowUpAsync(List<Guid> accountIds, DateTime startedAt, List<Guid> partners,
        CancellationToken cancellationToken)
    {
        await RunStepAsync("Apply rules", () => _ruleApplicationService.ApplyChangesAsync(startedAt, cancellationToken),
            cancellationToken);

        if (partners.Count > 0)
        {
            await RunStepAsync("Match transfers again",
                () => _transferMatchingService.MatchAroundAsync(partners, cancellationToken), cancellationToken);
        }

        await RunStepAsync("Match transfers", () => _transferMatchingService.MatchChangesAsync(cancellationToken),
            cancellationToken);

        await RunStepAsync("Sync bills", () => _billSyncService.SyncAsync(cancellationToken), cancellationToken);
        await RunStepAsync("Sync pay", () => _paySyncService.SyncAsync(cancellationToken), cancellationToken);

        await RunStepAsync("Refresh payday allocation",
            () => _paydayAllocationSyncService.RefreshAsync(cancellationToken), cancellationToken);

        foreach (Guid accountId in accountIds)
        {
            await RunStepAsync("Rebuild balance history",
                () => _balanceSnapshotService.RebuildHistoryAsync(accountId, cancellationToken), cancellationToken);
        }
    }

    /// <summary>
    /// Runs one step after an import or its undo, logging it when it fails rather than throwing.
    /// </summary>
    /// <param name="step">The step, e.g. Apply rules.</param>
    /// <param name="run">What it runs.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task RunStepAsync(string step, Func<Task> run, CancellationToken cancellationToken)
    {
        try
        {
            await run();
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            Logger.LogImportStepFailed(ex, step, UserId);
        }
    }

    /// <summary>
    /// One of the user's own accounts or cards that are shown.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="accountId">The account.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NotFoundException">It isn't one the user can import into.</exception>
    private async Task<BankAccount> OwnAccountAsync(FinanceTrackerContext context, Guid accountId,
        CancellationToken cancellationToken)
    {
        List<BankAccount> accounts = await OwnAccountsAsync(context, cancellationToken);
        BankAccount? account = accounts.Find(x => x.Id == accountId);

        if (account is null)
        {
            throw new NotFoundException("An account the user can't import into was asked for.");
        }

        return account;
    }

    /// <summary>
    /// Reads the file and matches its rows against the account. A CSV or QIF file without
    /// <paramref name="options"/> reads as the last one imported into the account did, unless guessing reads more of
    /// it.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="account">The account it's for.</param>
    /// <param name="content">The file's content.</param>
    /// <param name="options">How it reads, null to remember or guess.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<MatchedReading> ReadAndMatchAsync(FinanceTrackerContext context, BankAccount account,
        Stream content, ImportOptions? options, CancellationToken cancellationToken)
    {
        byte[] bytes = await content.ReadUpToAsync(FileUploads.MaxSize, FileUploads.TooBig, cancellationToken);

        if (bytes.Length == 0)
        {
            throw new DomainRuleException("The file is empty.");
        }

        string text = ImportText.Decode(bytes);
        ImportFormat format = ImportFormats.Detect(text);
        ImportReading reading = await ReadAsync(context, account.Id, text, format, options, cancellationToken);
        List<ImportRow> rows = reading.Rows;

        if (rows.Count == 0)
        {
            return new MatchedReading(format, reading, [], LooksReversed: false);
        }

        List<ExistingTransaction> existing = await ExistingAsync(context, account.Id, rows, cancellationToken);
        List<string> rowIds = ImportRowIds.For(rows);
        List<ImportMatch?> matches = ImportMatcher.Match(rows, rowIds, existing);

        for (int row = 0; row < rows.Count; row++)
        {
            rows[row].Match = matches[row];
        }

        bool looksReversed = false;

        if (CanTurnRound(format, reading.Options))
        {
            bool isCard = account.Kind == BankAccountKind.Card;
            looksReversed = ImportMatcher.LooksReversed(rows, rowIds, existing, matches, isCard);
        }

        return new MatchedReading(format, reading, rowIds, looksReversed);
    }

    /// <summary>
    /// Reads the file as <paramref name="options"/> says, or without them as the last file of its kind imported into
    /// the account read, unless guessing reads more of it.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="accountId">The account.</param>
    /// <param name="text">The file's text.</param>
    /// <param name="format">What kind of file it is.</param>
    /// <param name="options">How it reads, null to remember or guess.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<ImportReading> ReadAsync(FinanceTrackerContext context, Guid accountId, string text,
        ImportFormat format, ImportOptions? options, CancellationToken cancellationToken)
    {
        if (options is not null || format == ImportFormat.Ofx)
        {
            return Read(text, format, options);
        }

        ImportOptions? remembered = await RememberedAsync(context, accountId, format, cancellationToken);
        ImportReading guessed = Read(text, format, null);

        if (remembered is null)
        {
            return guessed;
        }

        ImportReading asBefore = Read(text, format, remembered);

        if (guessed.Rows.Count > asBefore.Rows.Count)
        {
            return guessed;
        }

        return asBefore;
    }

    /// <summary>
    /// How the newest file of <paramref name="format"/> imported into the account was read, null when there's none.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="accountId">The account.</param>
    /// <param name="format">What kind of file it is.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<ImportOptions?> RememberedAsync(FinanceTrackerContext context, Guid accountId,
        ImportFormat format, CancellationToken cancellationToken)
    {
        List<TransactionImport> imports = await context.TransactionImports.OwnedBy(UserId).AsNoTracking()
            .Where(x => x.AccountId == accountId)
            .ToListAsync(cancellationToken);

        foreach (TransactionImport import in imports.OrderByDescending(static x => x.Created))
        {
            ImportReadAs? readAs = ParseReadAs(import.ReadAs);

            if (readAs?.Format == format)
            {
                return readAs.Options;
            }
        }

        return null;
    }

    /// <summary>
    /// How a file was read, as kept with its import, null for an OFX file.
    /// </summary>
    /// <param name="matched">The file, read.</param>
    private static string? ReadAs(MatchedReading matched)
    {
        if (matched.Reading.Options is null)
        {
            return null;
        }

        return JsonSerializer.Serialize(new ImportReadAs(matched.Format, matched.Reading.Options), ApiJson.Options);
    }

    /// <summary>
    /// How a file was read, from what its import kept, null when it kept nothing or it can't be read any more.
    /// </summary>
    /// <param name="readAs">What the import kept.</param>
    private static ImportReadAs? ParseReadAs(string? readAs)
    {
        if (string.IsNullOrEmpty(readAs))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<ImportReadAs>(readAs, ApiJson.Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// The user's own accounts and cards that are shown, their copies of joint accounts whose other copy is shown
    /// left out.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<BankAccount>> OwnAccountsAsync(FinanceTrackerContext context,
        CancellationToken cancellationToken)
    {
        AccountsInView view = await _accountScope.ResolveAllAsync(context, cancellationToken);
        List<Guid> ownIds = view.OwnAccountIds.ToList();

        return await context.BankAccounts.OwnedBy(UserId).AsNoTracking()
            .Where(x => ownIds.Contains(x.Id))
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// The account's transactions from <see cref="ImportMatcher.MaxDaysApart"/> days before the rows' first day to as
    /// long after their last.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="accountId">The account.</param>
    /// <param name="rows">The file's rows.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<ExistingTransaction>> ExistingAsync(FinanceTrackerContext context, Guid accountId,
        List<ImportRow> rows, CancellationToken cancellationToken)
    {
        TimeZoneInfo timeZone = _timeProvider.LocalTimeZone;
        DateOnly first = rows.Min(static x => x.Date).AddDays(-ImportMatcher.MaxDaysApart);
        DateOnly last = rows.Max(static x => x.Date).AddDays(ImportMatcher.MaxDaysApart);

        DateTime fromUtc = TimeZoneInfo.ConvertTimeToUtc(first.ToDateTime(TimeOnly.MinValue), timeZone);
        DateTime toUtc = TimeZoneInfo.ConvertTimeToUtc(last.ToDateTime(TimeOnly.MaxValue), timeZone);

        List<BankTransaction> transactions = await context.BankTransactions.AsNoTracking()
            .Where(x => x.AccountId == accountId)
            .WhereEncryptedDayBetween(x => x.OccurredAt, fromUtc, toUtc, context)
            .ToListAsync(cancellationToken);

        // The dates are encrypted, so the exact days are kept once decrypted
        return transactions
            .Select(x => ToExisting(x, timeZone))
            .Where(x => x.Date >= first && x.Date <= last)
            .ToList();
    }

    /// <summary>
    /// A transaction as it's matched against.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="timeZone">Where the user is.</param>
    private static ExistingTransaction ToExisting(BankTransaction transaction, TimeZoneInfo timeZone)
    {
        DateTime local = TimeZoneInfo.ConvertTimeFromUtc(transaction.OccurredAt, timeZone);

        List<string> otherNames = [];
        AddName(otherNames, transaction.Metadata.MerchantName);
        AddName(otherNames, transaction.Metadata.CounterPartyPreferredName);

        return new ExistingTransaction(transaction.Id, transaction.ExternalId, DateOnly.FromDateTime(local),
            transaction.Amount, transaction.Description, otherNames);
    }

    /// <summary>
    /// Adds <paramref name="name"/> when there is one.
    /// </summary>
    /// <param name="names">The names.</param>
    /// <param name="name">The name, null or empty when the bank didn't give one.</param>
    private static void AddName(List<string> names, string? name)
    {
        if (!string.IsNullOrWhiteSpace(name))
        {
            names.Add(name);
        }
    }

    /// <summary>
    /// Whether the user can turn the file's money in and out round, a QIF file or a CSV with one amount column.
    /// </summary>
    /// <param name="format">What kind of file it is.</param>
    /// <param name="options">How it was read.</param>
    private static bool CanTurnRound(ImportFormat format, ImportOptions? options)
    {
        if (format == ImportFormat.Qif)
        {
            return true;
        }

        return format == ImportFormat.Csv && options?.Amount is not null;
    }

    /// <summary>
    /// Reads the file as its format.
    /// </summary>
    /// <param name="text">The file's text.</param>
    /// <param name="format">What kind of file it is.</param>
    /// <param name="options">How a CSV or QIF file reads, null to guess.</param>
    private static ImportReading Read(string text, ImportFormat format, ImportOptions? options)
    {
        if (format == ImportFormat.Ofx)
        {
            return OfxImportReader.Read(text);
        }

        if (format == ImportFormat.Qif)
        {
            return QifImportReader.Read(text, options);
        }

        return CsvImportReader.Read(text, options);
    }

    /// <summary>
    /// What the file reads as, as the API returns it, its first transactions and problems only.
    /// </summary>
    /// <param name="matched">The file, read and matched.</param>
    /// <param name="account">The account it's going into, whose currency its amounts are taken to be in.</param>
    private static ImportPreview ToPreview(MatchedReading matched, BankAccount account)
    {
        ImportReading reading = matched.Reading;
        List<ImportRow> rows = reading.Rows;

        return new ImportPreview
        {
            Format = matched.Format,
            Options = reading.Options,
            ColumnNames = reading.ColumnNames,
            SampleLines = reading.SampleLines,
            DateFormats = reading.DateFormats,
            RowCount = rows.Count,
            Rows = rows.Take(ImportPreview.MaxRows).ToList(),
            From = rows.Count > 0 ? rows.Min(static x => x.Date) : null,
            To = rows.Count > 0 ? rows.Max(static x => x.Date) : null,
            MoneyIn = rows.Where(static x => x.Amount > 0).Sum(static x => x.Amount),
            MoneyOut = -rows.Where(static x => x.Amount < 0).Sum(static x => x.Amount),
            AlreadyHereCount = rows.Count(static x => x.Match is { Kind: not ImportMatchKind.Possible }),
            PossiblyHereCount = rows.Count(static x => x.Match is { Kind: ImportMatchKind.Possible }),
            LooksReversed = matched.LooksReversed,
            ProblemCount = reading.Problems.Count,
            Problems = reading.Problems.Take(ImportPreview.MaxProblems).ToList(),
            Currency = account.Currency,
            FileCurrency = OtherFileCurrency(reading.Currency, account.Currency)
        };
    }

    /// <summary>
    /// The file's currency in upper case when it says one that isn't the account's, otherwise null.
    /// </summary>
    /// <param name="fileCurrency">The currency the file says it's in, null for none.</param>
    /// <param name="accountCurrency">The account's currency.</param>
    private static string? OtherFileCurrency(string? fileCurrency, string accountCurrency)
    {
        if (fileCurrency is null || string.Equals(fileCurrency, accountCurrency, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return fileCurrency.ToUpperInvariant();
    }
}
