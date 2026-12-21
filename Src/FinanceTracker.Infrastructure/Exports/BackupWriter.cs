using System.IO.Compression;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using FinanceTracker.Contracts.Documents;
using FinanceTracker.Contracts.Exports;
using FinanceTracker.Contracts.Renewals;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common.Exports;
using FinanceTracker.Infrastructure.EmergencyPacks;

namespace FinanceTracker.Infrastructure.Exports;

/// <inheritdoc cref="IBackupWriter"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IBackupWriter>]
public sealed class BackupWriter : IBackupWriter
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly IAccountService _accountService;
    private readonly ITransactionsService _transactionsService;
    private readonly IBillsService _billsService;
    private readonly IBudgetsService _budgetsService;
    private readonly IDebtsService _debtsService;
    private readonly ISavingsGoalsService _savingsGoalsService;
    private readonly IRulesService _rulesService;
    private readonly IClassificationService _classificationService;
    private readonly IPlacesService _placesService;
    private readonly IMoneyOwedService _moneyOwedService;
    private readonly ISettleUpService _settleUpService;
    private readonly ISavedViewsService _savedViewsService;
    private readonly ICalendarService _calendarService;
    private readonly IHouseholdMemberService _householdMemberService;
    private readonly IPayPeriodsService _payPeriodsService;
    private readonly IPaydayAllocationService _paydayAllocationService;
    private readonly INetWorthService _netWorthService;
    private readonly IAssetsService _assetsService;
    private readonly IRenewalsService _renewalsService;
    private readonly IEmergencyPackStore _emergencyPackStore;
    private readonly ITaxYearService _taxYearService;
    private readonly IDocumentsService _documentsService;
    private readonly IImportsService _importsService;
    private readonly TimeProvider _timeProvider;
    private readonly IEnumerable<IBackupSection> _sections;

    /// <param name="accountService">Gives the accounts.</param>
    /// <param name="transactionsService">Gives the transactions.</param>
    /// <param name="billsService">Gives the bills.</param>
    /// <param name="budgetsService">Gives the budgets.</param>
    /// <param name="debtsService">Gives the debts.</param>
    /// <param name="savingsGoalsService">Gives the savings goals.</param>
    /// <param name="rulesService">Gives the rules.</param>
    /// <param name="classificationService">Gives the tags.</param>
    /// <param name="placesService">Gives the places the user renamed.</param>
    /// <param name="moneyOwedService">Gives the money the user expects back.</param>
    /// <param name="settleUpService">Gives what's owed with the people in the household.</param>
    /// <param name="savedViewsService">Gives the saved views.</param>
    /// <param name="calendarService">Gives the calendar.</param>
    /// <param name="householdMemberService">Gives the household members.</param>
    /// <param name="payPeriodsService">Gives the user's pay.</param>
    /// <param name="paydayAllocationService">Gives the user's payday allocation.</param>
    /// <param name="netWorthService">Gives net worth.</param>
    /// <param name="assetsService">Gives the assets.</param>
    /// <param name="renewalsService">Gives the renewals.</param>
    /// <param name="emergencyPackStore">Gives what the user added to their "if something happens to me" pack.</param>
    /// <param name="taxYearService">Gives the tax year and its allowances.</param>
    /// <param name="documentsService">Gives the documents kept with transactions and their files.</param>
    /// <param name="importsService">Gives the files imported.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="sections">The modules' own data, each in its own file.</param>
    public BackupWriter(IAccountService accountService, ITransactionsService transactionsService,
        IBillsService billsService, IBudgetsService budgetsService, IDebtsService debtsService,
        ISavingsGoalsService savingsGoalsService, IRulesService rulesService,
        IClassificationService classificationService, IPlacesService placesService,
        IMoneyOwedService moneyOwedService, ISettleUpService settleUpService,
        ISavedViewsService savedViewsService, ICalendarService calendarService,
        IHouseholdMemberService householdMemberService, IPayPeriodsService payPeriodsService,
        IPaydayAllocationService paydayAllocationService, INetWorthService netWorthService,
            IAssetsService assetsService,
        IRenewalsService renewalsService, IEmergencyPackStore emergencyPackStore, ITaxYearService taxYearService,
        IDocumentsService documentsService, IImportsService importsService, TimeProvider timeProvider,
            IEnumerable<IBackupSection> sections)
    {
        _accountService = accountService;
        _transactionsService = transactionsService;
        _billsService = billsService;
        _budgetsService = budgetsService;
        _debtsService = debtsService;
        _savingsGoalsService = savingsGoalsService;
        _rulesService = rulesService;
        _classificationService = classificationService;
        _placesService = placesService;
        _moneyOwedService = moneyOwedService;
        _settleUpService = settleUpService;
        _savedViewsService = savedViewsService;
        _calendarService = calendarService;
        _householdMemberService = householdMemberService;
        _payPeriodsService = payPeriodsService;
        _paydayAllocationService = paydayAllocationService;
        _netWorthService = netWorthService;
        _assetsService = assetsService;
        _renewalsService = renewalsService;
        _emergencyPackStore = emergencyPackStore;
        _taxYearService = taxYearService;
        _documentsService = documentsService;
        _importsService = importsService;
        _timeProvider = timeProvider;
        _sections = sections;
    }

    /// <inheritdoc/>
    public async Task WriteAsync(Stream destination, ExportBackup backup, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(backup);

        DateTimeOffset exportedAt = _timeProvider.GetUtcNow();
        Dictionary<string, int> files = [];

        // Written straight into the response. Since .NET 11 a zip entry closes without a synchronous write, which an
        // HTTP response refuses
        await using ZipArchive archive = await ZipArchive.CreateAsync(destination, ZipArchiveMode.Create,
            leaveOpen: true, entryNameEncoding: null, cancellationToken);
        BackupZip zip = new(archive, backup.Password);

        // Accounts without their transactions, which have a file of their own
        files["accounts.json"] = await WriteListAsync(zip, "accounts.json",
            _accountService.GetAccountsAndMostRecentTransactionsAsync(0, cancellationToken), cancellationToken);

        files["transactions.json"] = await WriteListAsync(zip, "transactions.json",
            _transactionsService.GetAllTransactionsAsync(new FilterTransactions(), cancellationToken),
            cancellationToken);

        files["transactions.csv"] = await WriteTransactionsCsvAsync(zip, cancellationToken);

        // The files transactions were imported from, which each imported transaction points at
        files["imports.json"] = await WriteListAsync(zip, "imports.json",
            (await _importsService.GetImportsAsync(cancellationToken)).ToAsyncEnumerable(), cancellationToken);

        // Their own, not those someone else shares with them
        files["bills.json"] = await WriteListAsync(zip, "bills.json",
            _billsService.GetBillsAsync(cancellationToken).Where(static x => x.SharedBy is null),
            cancellationToken);

        // Monthly ones, then one-offs, which have their days and total
        files["budgets.json"] = await WriteListAsync(zip, "budgets.json",
            _budgetsService.GetBudgetsAsync(cancellationToken)
                .Concat(_budgetsService.GetOneOffBudgetsAsync(cancellationToken))
                .Where(static x => x.SharedBy is null),
            cancellationToken);

        // Money moved to or from their own budgets
        files["budget-moves.json"] = await WriteListAsync(zip, "budget-moves.json",
            _budgetsService.GetMovesAsync(cancellationToken), cancellationToken);

        // Their own, not those someone else shares with them
        files["debts.json"] = await WriteListAsync(zip, "debts.json",
            _debtsService.GetDebtsAsync(cancellationToken).Where(static x => x.SharedBy is null),
            cancellationToken);

        files["savings-goals.json"] = await WriteListAsync(zip, "savings-goals.json",
            _savingsGoalsService.GetSavingsGoalsAsync(cancellationToken).Where(static x => x.SharedBy is null),
            cancellationToken);

        // Their own, not those someone else shares with them
        files["rules.json"] = await WriteListAsync(zip, "rules.json",
            _rulesService.GetRulesAsync(cancellationToken).Where(static x => x.SharedBy is null), cancellationToken);

        // Their own, not those someone else shares with them
        files["tags.json"] = await WriteListAsync(zip, "tags.json",
            _classificationService.GetAllCustomClassificationsAsync(cancellationToken)
                .Where(static x => x.SharedBy is null), cancellationToken);

        files["tag-group-split.json"] = await WriteOneAsync(zip, "tag-group-split.json",
            await _classificationService.GetTagGroupSplitAsync(cancellationToken), cancellationToken);

        files["place-renames.json"] = await WriteListAsync(zip, "place-renames.json",
            _placesService.GetRenamedPlacesAsync(cancellationToken), cancellationToken);

        files["money-owed.json"] = await WriteListAsync(zip, "money-owed.json",
            _moneyOwedService.GetOwedAsync(cancellationToken), cancellationToken);

        // What's owed with each person and how it was settled, a linked user's side included as they see it too
        files["settle-up.json"] = await WriteListAsync(zip, "settle-up.json",
            _settleUpService.GetPeopleAsync(cancellationToken), cancellationToken);

        // Their own, not those someone else shares with them
        files["saved-views.json"] = await WriteListAsync(zip, "saved-views.json",
            (await _savedViewsService.GetSavedViewsAsync(cancellationToken))
                .Where(static x => x.SharedBy is null)
                .ToAsyncEnumerable(), cancellationToken);

        files["calendar-events.json"] = await WriteListAsync(zip, "calendar-events.json",
            _calendarService.GetEventsAsync(cancellationToken).Where(static x => x.SharedBy is null),
            cancellationToken);

        files["household.json"] = await WriteListAsync(zip, "household.json",
            _householdMemberService.GetHouseholdMembersAsync(cancellationToken), cancellationToken);

        files["pay.json"] = await WriteOneAsync(zip, "pay.json",
            await _payPeriodsService.GetYourPayAsync(cancellationToken), cancellationToken);

        files["payday-allocation.json"] = await WriteOneAsync(zip, "payday-allocation.json",
            await _paydayAllocationService.GetAllocationAsync(cancellationToken), cancellationToken);

        // From the first snapshot, history that can't be rebuilt once the bank no longer sends those transactions
        files["net-worth.json"] = await WriteOneAsync(zip, "net-worth.json",
            await _netWorthService.GetNetWorthAsync(from: null, cancellationToken), cancellationToken);

        // Their own, not those someone else shares with them, each with its history of values
        files["assets.json"] = await WriteListAsync(zip, "assets.json",
            _assetsService.GetAssetsAsync(cancellationToken).Where(static x => x.SharedBy is null), cancellationToken);

        // Their own, each with when it was renewed before. Their files are with the documents
        List<Renewal> renewals = (await _renewalsService.GetRenewalsAsync(cancellationToken))
            .Where(static x => x.SharedBy is null)
            .ToList();

        files["renewals.json"] = await WriteListAsync(zip, "renewals.json", renewals.ToAsyncEnumerable(),
            cancellationToken);

        // Who to contact and the free text, not the pack itself, which is made from the rest when it's asked for
        files["emergency-pack.json"] = await WriteOneAsync(zip, "emergency-pack.json",
            await _emergencyPackStore.GetAsync(cancellationToken), cancellationToken);

        // The current tax year with the allowances it's measured against. What was paid into ISA assets from
        // elsewhere is with each asset
        files["tax-year.json"] = await WriteOneAsync(zip, "tax-year.json",
            await _taxYearService.GetTaxYearAsync(null, cancellationToken), cancellationToken);

        files["balance-history.json"] = await WriteListAsync(zip, "balance-history.json",
            _netWorthService.GetBalanceHistoriesAsync(from: null, cancellationToken), cancellationToken);

        // Only when asked for, as the files can make it much bigger
        if (backup.IncludeDocuments)
        {
            files["documents.json"] = await WriteDocumentsAsync(zip, renewals, cancellationToken);
        }

        foreach (IBackupSection section in _sections)
        {
            BackupSectionData data = await section.ReadAsync(cancellationToken);
            await WriteOneAsync(zip, section.FileName, data.Data, cancellationToken);
            files[section.FileName] = data.Records;
        }

        await WriteOneAsync(zip, "manifest.json", new BackupManifest
        {
            AppVersion = AppVersion(),
            ExportedAt = exportedAt,
            Files = files
        }, cancellationToken);
    }

    /// <param name="zip">The backup.</param>
    /// <param name="name">The file's name in the backup.</param>
    /// <param name="records">The records to write.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>How many records it holds.</returns>
    private static async Task<int> WriteListAsync<T>(BackupZip zip, string name, IAsyncEnumerable<T> records,
        CancellationToken cancellationToken)
    {
        int count = 0;
        await using Stream entry = await zip.OpenEntryAsync(name, cancellationToken);
        await JsonSerializer.SerializeAsync(entry, Counted(records, () => count++), Json, cancellationToken);
        return count;
    }

    /// <param name="zip">The backup.</param>
    /// <param name="name">The file's name in the backup.</param>
    /// <param name="record">The record to write.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>1, the one record it holds.</returns>
    private static async Task<int> WriteOneAsync<T>(BackupZip zip, string name, T record,
        CancellationToken cancellationToken)
    {
        await using Stream entry = await zip.OpenEntryAsync(name, cancellationToken);
        await JsonSerializer.SerializeAsync(entry, record, Json, cancellationToken);
        return 1;
    }

    /// <summary>
    /// Writes the documents on the transactions and renewals in the backup to <c>documents.json</c>, and each one's
    /// file, as it was added and under its own name, in <see cref="BackupDocument.Folder"/>.
    /// </summary>
    /// <param name="zip">The backup.</param>
    /// <param name="renewals">The renewals in the backup.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>How many documents it holds.</returns>
    private async Task<int> WriteDocumentsAsync(BackupZip zip, List<Renewal> renewals,
        CancellationToken cancellationToken)
    {
        List<Document> documents = (await _documentsService.GetDocumentedTransactionsAsync(cancellationToken))
            .SelectMany(static x => x.Documents)
            .ToList();

        foreach (Renewal renewal in renewals.Where(static x => x.DocumentCount > 0))
        {
            documents.AddRange(await _documentsService.GetRenewalDocumentsAsync(renewal.Id, cancellationToken));
        }

        List<BackupDocument> listed = [];
        HashSet<string> taken = new(StringComparer.OrdinalIgnoreCase);
        foreach (Document document in documents)
        {
            string path = UniquePath(document.FileName, taken);

            // Photos and PDFs are compressed already
            await using (Stream entry = await zip.OpenEntryAsync(path, CompressionLevel.NoCompression,
                             cancellationToken))
            {
                await _documentsService.WriteDocumentFileAsync(document.Id, entry, cancellationToken);
            }

            listed.Add(new BackupDocument
            {
                Id = document.Id,
                TransactionId = document.TransactionId,
                RenewalId = document.RenewalId,
                Kind = document.Kind,
                FileName = document.FileName,
                ContentType = document.ContentType,
                AddedAt = document.AddedAt,
                AddedBy = document.AddedBy,
                Text = document.Text,
                File = path
            });
        }

        return await WriteListAsync(zip, "documents.json", listed.ToAsyncEnumerable(), cancellationToken);
    }

    /// <summary>
    /// Where a document's file goes in the zip, under its own name, numbered when another has the name already, e.g.
    /// <c>documents/till (2).jpg</c>.
    /// </summary>
    /// <param name="fileName">The document's file name, without folders as it's kept.</param>
    /// <param name="taken">The paths given so far, which this one joins.</param>
    private static string UniquePath(string fileName, HashSet<string> taken)
    {
        string path = $"{BackupDocument.Folder}/{fileName}";
        string name = Path.GetFileNameWithoutExtension(fileName);
        string extension = Path.GetExtension(fileName);
        int number = 1;
        while (taken.Contains(path))
        {
            number++;
            path = $"{BackupDocument.Folder}/{name} ({number}){extension}";
        }

        taken.Add(path);
        return path;
    }

    /// <param name="zip">The backup.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>How many transactions it holds.</returns>
    private async Task<int> WriteTransactionsCsvAsync(BackupZip zip, CancellationToken cancellationToken)
    {
        int count = 0;
        await using Stream entry = await zip.OpenEntryAsync("transactions.csv", cancellationToken);
        IAsyncEnumerable<Transaction> transactions =
            _transactionsService.GetAllTransactionsAsync(new FilterTransactions(), cancellationToken);
        await TransactionCsv.WriteAsync(Counted(transactions, () => count++), entry, _timeProvider.LocalTimeZone,
            cancellationToken);
        return count;
    }

    /// <summary>
    /// <paramref name="records"/>, calling <paramref name="counted"/> for each as it passes.
    /// </summary>
    /// <typeparam name="T">The records' type.</typeparam>
    /// <param name="records">The records.</param>
    /// <param name="counted">Counts one.</param>
    private static async IAsyncEnumerable<T> Counted<T>(IAsyncEnumerable<T> records, Action counted)
    {
        await foreach (T record in records)
        {
            counted();
            yield return record;
        }
    }

    /// <summary>
    /// The app's version as built, for the manifest.
    /// </summary>
    private static string AppVersion() =>
        typeof(BackupWriter).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? "unknown";
}
