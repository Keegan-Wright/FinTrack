using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Imports;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Common.Persistence;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.Imports;

/// <inheritdoc cref="IImportsService"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IImportsService>]
public sealed class ImportsService : ServiceBase<ImportsService>, IImportsService
{
    private readonly IAccountScope _accountScope;
    private readonly TimeProvider _timeProvider;

    /// <param name="currentUser">The signed in user.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="accountScope">Which accounts are the user's own.</param>
    /// <param name="timeProvider">Where the user is, so a transaction falls on the day it was there.</param>
    public ImportsService(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<ImportsService> logger,
        IAccountScope accountScope, TimeProvider timeProvider)
        : base(currentUser, financeTrackerContextFactory, logger)
    {
        _accountScope = accountScope;
        _timeProvider = timeProvider;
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

        List<BankAccount> accounts = await OwnAccountsAsync(context, cancellationToken);
        BankAccount? account = accounts.Find(x => x.Id == accountId);

        if (account is null)
        {
            throw new NotFoundException("An account the user can't import into was asked for.");
        }

        byte[] bytes = await content.ReadUpToAsync(FileUploads.MaxSize, FileUploads.TooBig, cancellationToken);

        if (bytes.Length == 0)
        {
            throw new DomainRuleException("The file is empty.");
        }

        string text = ImportText.Decode(bytes);
        ImportFormat format = ImportFormats.Detect(text);
        ImportReading reading = Read(text, format, options);
        List<ImportRow> rows = reading.Rows;

        if (rows.Count == 0)
        {
            return ToPreview(format, reading, looksReversed: false);
        }

        List<ExistingTransaction> existing = await ExistingAsync(context, accountId, rows, cancellationToken);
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

        return ToPreview(format, reading, looksReversed);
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
    /// <param name="format">What kind of file it is.</param>
    /// <param name="reading">What it reads as, its rows matched.</param>
    /// <param name="looksReversed">Whether its money in and out look the wrong way round.</param>
    private static ImportPreview ToPreview(ImportFormat format, ImportReading reading, bool looksReversed)
    {
        List<ImportRow> rows = reading.Rows;

        return new ImportPreview
        {
            Format = format,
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
            LooksReversed = looksReversed,
            ProblemCount = reading.Problems.Count,
            Problems = reading.Problems.Take(ImportPreview.MaxProblems).ToList()
        };
    }
}
