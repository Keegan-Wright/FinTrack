using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Imports;
using FinanceTracker.Contracts.OtherApps;
using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Domain.Classifications;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Rules;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.OtherApps;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Infrastructure.Imports;

/// <content>
/// Bringing over everything in another app's own export, rather than one account's file.
/// </content>
public sealed partial class ImportsService
{
    /// <inheritdoc/>
    public async Task<AppImportPreview> PreviewAppImportAsync(string fileName, Stream content,
        AppImportOptions? options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        AppImportPlan plan = await PlanAppImportAsync(context, fileName, content, options, cancellationToken);

        return plan.ToPreview();
    }

    /// <inheritdoc/>
    public async Task<AppImportResult> ImportFromAppAsync(string fileName, Stream content, AppImportOptions options,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(options);

        DateTime startedAt = _timeProvider.GetUtcNow().UtcDateTime;

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        AppImportPlan plan = await PlanAppImportAsync(context, fileName, content, options, cancellationToken);

        if (plan.IsEmpty)
        {
            throw new DomainRuleException("There's nothing new to bring over.");
        }

        context.CustomClassifications.AddRange(plan.NewTags);
        context.TransactionImports.AddRange(plan.Imports);
        context.BankTransactions.AddRange(plan.NewTransactions);
        context.Budgets.AddRange(plan.NewBudgets);
        context.Rules.AddRange(plan.NewRules);
        await context.SaveChangesAsync(cancellationToken);

        AppImportResult result = new()
        {
            Added = plan.NewTransactions.Count,
            Tagged = plan.TaggedCount,
            Tags = plan.NewTags.Count,
            Budgets = plan.NewBudgets.Count,
            Rules = plan.NewRules.Count
        };

        Logger.LogImportedFromApp(UserId, result.Added, result.Tagged, result.Tags, result.Budgets, result.Rules);

        await FollowUpAsync(plan.Imports.ConvertAll(static x => x.AccountId), startedAt, [], cancellationToken);

        return result;
    }

    /// <summary>
    /// Reads the export and works out everything bringing it over does, saving nothing.
    /// </summary>
    /// <param name="context">The context to read through. What it reads is changed as it would be saved.</param>
    /// <param name="fileName">What the export is called.</param>
    /// <param name="content">The export.</param>
    /// <param name="options">What the user chose, null for the suggestions.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<AppImportPlan> PlanAppImportAsync(FinanceTrackerContext context, string fileName,
        Stream content, AppImportOptions? options, CancellationToken cancellationToken)
    {
        byte[] bytes = await content.ReadUpToAsync(FileUploads.MaxSize, FileUploads.TooBig, cancellationToken);

        if (bytes.Length == 0)
        {
            throw new DomainRuleException("The file is empty.");
        }

        options ??= new AppImportOptions();
        AppData data = AppFiles.Read(bytes, options.DateFormat, _timeProvider.Today);
        List<BankAccount> accounts = await OwnAccountsAsync(context, cancellationToken);
        List<Guid?> accountIds = AccountsFor(data, accounts, options);

        List<CustomClassification> tags = await context.CustomClassifications.OwnedBy(UserId)
            .ToListAsync(cancellationToken);

        AppImportPlan plan = new(data, UserId, tags, accountIds, _timeProvider.GetUtcNow().UtcDateTime,
            _timeProvider.LocalTimeZone);

        for (int index = 0; index < data.Accounts.Count; index++)
        {
            AppAccount from = data.Accounts[index];
            BankAccount? into = accounts.Find(x => x.Id == accountIds[index]);

            if (into is null)
            {
                plan.LeaveOut(from);
                continue;
            }

            List<ImportRow> rows = await MatchedRowsAsync(context, into.Id, from, cancellationToken);
            Dictionary<Guid, BankTransaction> matched = await MatchedAsync(context, rows, cancellationToken);
            plan.Add(from, into, rows, matched, fileName, options.IncludePossible);
        }

        // Names are encrypted, so whole budgets and rules are read for them
        List<Budget> budgets = await context.Budgets.OwnedBy(UserId).AsNoTracking().ToListAsync(cancellationToken);
        plan.AddBudgets(budgets.Select(static x => x.Name), options.IncludeBudgets);

        List<Rule> rules = await context.Rules.OwnedBy(UserId).AsNoTracking().ToListAsync(cancellationToken);
        int firstOrder = rules.Select(static x => x.Order).DefaultIfEmpty(-1).Max() + 1;
        plan.AddRules(rules.Select(static x => x.Name), firstOrder, options.IncludeRules);

        return plan;
    }

    /// <summary>
    /// The account each of the export's goes into, as the user chose or suggested by name.
    /// </summary>
    /// <param name="data">The export.</param>
    /// <param name="accounts">The accounts the user can import into.</param>
    /// <param name="options">What the user chose, no accounts for the suggestions.</param>
    /// <exception cref="DomainRuleException">Two go into the same one, or the choices are for another export.
    /// </exception>
    /// <exception cref="NotFoundException">One isn't an account the user can import into.</exception>
    private static List<Guid?> AccountsFor(AppData data, List<BankAccount> accounts, AppImportOptions options)
    {
        if (options.AccountIds.Count == 0)
        {
            return AppAccountMatcher.Suggest(data.Accounts.ConvertAll(static x => x.Name), accounts);
        }

        if (options.AccountIds.Count != data.Accounts.Count)
        {
            throw new DomainRuleException("The export has changed since you chose its accounts. Choose it again.");
        }

        List<Guid> chosen = options.AccountIds.OfType<Guid>().ToList();

        if (chosen.Distinct().Count() != chosen.Count)
        {
            throw new DomainRuleException("Choose a different account for each of the export's.");
        }

        if (chosen.Exists(x => !accounts.Exists(account => account.Id == x)))
        {
            throw new NotFoundException("An account the user can't import into was asked for.");
        }

        return options.AccountIds;
    }

    /// <summary>
    /// One of the export's accounts' transactions as import rows, matched to those already in the user's.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="accountId">The user's account.</param>
    /// <param name="from">The export's.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<ImportRow>> MatchedRowsAsync(FinanceTrackerContext context, Guid accountId,
        AppAccount from, CancellationToken cancellationToken)
    {
        List<ImportRow> rows = from.Transactions
            .Select(static (x, index) => new ImportRow
            {
                Line = index + 1, Date = x.Date, Description = x.Description, Amount = x.Amount
            })
            .ToList();

        if (rows.Count == 0)
        {
            return rows;
        }

        List<ExistingTransaction> existing = await ExistingAsync(context, accountId, rows, cancellationToken);
        List<ImportMatch?> matches = ImportMatcher.Match(rows, ImportRowIds.For(rows), existing);

        for (int row = 0; row < rows.Count; row++)
        {
            rows[row].Match = matches[row];
        }

        return rows;
    }

    /// <summary>
    /// The transactions the rows are, to give the export's tags to, by id.
    /// </summary>
    /// <param name="context">The context to read and change them through.</param>
    /// <param name="rows">The rows, matched.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<Dictionary<Guid, BankTransaction>> MatchedAsync(FinanceTrackerContext context,
        List<ImportRow> rows, CancellationToken cancellationToken)
    {
        List<Guid> ids = rows
            .Where(static x => x.Match is { Kind: not ImportMatchKind.Possible })
            .Select(static x => x.Match!.TransactionId)
            .ToList();

        return await context.BankTransactions.OwnedBy(UserId)
            .Where(x => ids.Contains(x.Id))
            .ToDictionaryAsync(static x => x.Id, cancellationToken);
    }
}
