using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Imports;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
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

    /// <param name="currentUser">The signed in user.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="accountScope">Which accounts are the user's own.</param>
    public ImportsService(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<ImportsService> logger,
        IAccountScope accountScope)
        : base(currentUser, financeTrackerContextFactory, logger)
    {
        _accountScope = accountScope;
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

        if (!accounts.Exists(x => x.Id == accountId))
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

        return ToPreview(format, reading);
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
    /// <param name="reading">What it reads as.</param>
    private static ImportPreview ToPreview(ImportFormat format, ImportReading reading)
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
            ProblemCount = reading.Problems.Count,
            Problems = reading.Problems.Take(ImportPreview.MaxProblems).ToList()
        };
    }
}
