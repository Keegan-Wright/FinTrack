using FinanceTracker.Contracts;
using FinanceTracker.Contracts.OtherApps;
using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Domain.Classifications;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.OpenBanking.Transfers;
using FinanceTracker.Domain.Rules;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Infrastructure.OtherApps;

/// <inheritdoc cref="IAppExporter"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IAppExporter>]
public sealed class AppExporter : IAppExporter
{
    private readonly ICurrentUser _currentUser;
    private readonly IDbContextFactory<FinanceTrackerContext> _contextFactory;
    private readonly IAccountScope _accountScope;
    private readonly TimeProvider _timeProvider;

    /// <param name="currentUser">The signed in user.</param>
    /// <param name="contextFactory">Makes the contexts it reads through.</param>
    /// <param name="accountScope">Which accounts are the user's own.</param>
    /// <param name="timeProvider">Where the user is, so a transaction falls on the day it was there.</param>
    public AppExporter(ICurrentUser currentUser, IDbContextFactory<FinanceTrackerContext> contextFactory,
        IAccountScope accountScope, TimeProvider timeProvider)
    {
        _currentUser = currentUser;
        _contextFactory = contextFactory;
        _accountScope = accountScope;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public async Task<AppExportSummary> SummariseAsync(OtherApp app, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context = await _contextFactory.CreateDbContextAsync(cancellationToken);

        List<BankAccount> accounts = await OwnAccountsAsync(context, cancellationToken);
        List<Guid> accountIds = accounts.ConvertAll(static x => x.Id);

        int transactions = await context.BankTransactions
            .CountAsync(x => accountIds.Contains(x.AccountId) && !x.IsPending, cancellationToken);

        AppData data = await ReadPlansAsync(context, app, accounts, cancellationToken);

        return new AppExportSummary
        {
            App = app,
            AccountCount = accounts.Count,
            TransactionCount = transactions,
            BudgetCount = data.Budgets.Count,
            RuleCount = data.Rules.Select(static x => x.Name).Distinct().Count(),
            LeftOut = [.. data.BudgetsLeftOut, .. data.RulesLeftOut],
            PartRules = data.Rules
                .Where(static x => x.Without is not null)
                .Select(static x => new AppImportRule { Name = x.Name, Without = x.Without })
                .ToList()
        };
    }

    /// <inheritdoc/>
    public async Task WriteAsync(OtherApp app, Stream destination, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(destination);

        await using FinanceTrackerContext context = await _contextFactory.CreateDbContextAsync(cancellationToken);

        List<BankAccount> accounts = await OwnAccountsAsync(context, cancellationToken);
        AppData plans = await ReadPlansAsync(context, app, accounts, cancellationToken);
        AppData data = plans with { Accounts = await ReadAccountsAsync(context, accounts, cancellationToken) };

        byte[] file = Write(data);
        await destination.WriteAsync(file, cancellationToken);
    }

    /// <summary>
    /// The file for its app.
    /// </summary>
    /// <param name="data">What goes in it.</param>
    private byte[] Write(AppData data) => data.App switch
    {
        OtherApp.Actual => ActualWriter.Write(data, _timeProvider.Today),
        OtherApp.Firefly => FireflyWriter.Write(data, _timeProvider.Today),
        _ => YnabWriter.Write(data)
    };

    /// <summary>
    /// The user's own accounts and cards that are shown, by name.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<BankAccount>> OwnAccountsAsync(FinanceTrackerContext context,
        CancellationToken cancellationToken)
    {
        AccountsInView view = await _accountScope.ResolveAllAsync(context, cancellationToken);
        List<Guid> ownIds = view.OwnAccountIds.ToList();

        List<BankAccount> accounts = await context.BankAccounts.OwnedBy(_currentUser.UserId).AsNoTracking()
            .Where(x => ownIds.Contains(x.Id))
            .ToListAsync(cancellationToken);

        // Names are encrypted, so they're sorted once decrypted
        return accounts.OrderBy(static x => x.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(static x => x.Id)
            .ToList();
    }

    /// <summary>
    /// The user's own budgets and rules, those the app can't have left out with why.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="app">The app they're for.</param>
    /// <param name="accounts">The accounts going.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<AppData> ReadPlansAsync(FinanceTrackerContext context, OtherApp app,
        List<BankAccount> accounts, CancellationToken cancellationToken)
    {
        Dictionary<Guid, string> accountNames = Names(accounts);
        Dictionary<Guid, string> tags = await TagNamesAsync(context, cancellationToken);

        List<Budget> budgets = await context.Budgets.OwnedBy(_currentUser.UserId).AsNoTracking()
            .ToListAsync(cancellationToken);

        List<Rule> rules = await context.Rules.OwnedBy(_currentUser.UserId).AsNoTracking()
            .OrderBy(static x => x.Order)
            .ThenBy(static x => x.Id)
            .ToListAsync(cancellationToken);

        AppData data = new() { App = app };

        foreach (Budget budget in budgets.OrderBy(static x => x.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            string? problem = BudgetProblem(budget, app, accountNames, data.Budgets, tags);

            if (problem is not null)
            {
                data.BudgetsLeftOut.Add(new AppLeftOut { Name = budget.Name, Reason = problem });
                continue;
            }

            data.Budgets.Add(new AppBudget(budget.Name, NamesOf(budget.TagIds, tags), budget.Limits.ToList(),
                budget.RolloverMode) { Accounts = NamesOf(budget.AccountIds, accountNames) });
        }

        FinTrackRules converter = new(app, tags, accountNames);

        foreach (Rule rule in rules)
        {
            converter.Add(rule, data.Rules, data.RulesLeftOut);
        }

        return data;
    }

    /// <summary>
    /// Why a budget can't go, null when it can. Firefly III puts each payment under a budget by name, so any will do.
    /// The others give an amount to one category.
    /// </summary>
    /// <param name="budget">The budget.</param>
    /// <param name="app">The app it's for.</param>
    /// <param name="accountNames">The accounts going, by id.</param>
    /// <param name="going">The budgets going so far.</param>
    /// <param name="tags">The tags' names by id.</param>
    private static string? BudgetProblem(Budget budget, OtherApp app, Dictionary<Guid, string> accountNames,
        List<AppBudget> going, Dictionary<Guid, string> tags)
    {
        string name = OtherAppNames.Of(app);

        if (budget.IsOneOff)
        {
            return $"It's a one-off budget, and {name}'s are monthly";
        }

        if (budget.CoversNothing)
        {
            return "It has no tags or accounts any more";
        }

        if (budget.AccountIds.Any(x => !accountNames.ContainsKey(x)))
        {
            return "It covers an account that isn't going";
        }

        if (app == OtherApp.Firefly)
        {
            return null;
        }

        if (budget.AccountIds.Count > 0)
        {
            return $"It covers chosen accounts, and {name}'s cover them all";
        }

        List<string> covers = NamesOf(budget.TagIds, tags);

        if (going.Exists(x => x.Tags.Intersect(covers).Any()))
        {
            return "Another budget going covers one of its tags";
        }

        return null;
    }

    /// <summary>
    /// The accounts with their settled transactions and what each held before the first.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="accounts">The accounts.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<AppAccount>> ReadAccountsAsync(FinanceTrackerContext context, List<BankAccount> accounts,
        CancellationToken cancellationToken)
    {
        List<Guid> accountIds = accounts.ConvertAll(static x => x.Id);
        Dictionary<Guid, string> accountNames = Names(accounts);
        Dictionary<Guid, string> tags = await TagNamesAsync(context, cancellationToken);

        List<BankTransaction> transactions = await context.BankTransactions.AsNoTracking()
            .Where(x => accountIds.Contains(x.AccountId) && !x.IsPending)
            .ToListAsync(cancellationToken);

        Dictionary<Guid, BankTransaction> byId = transactions.ToDictionary(static x => x.Id);
        ILookup<Guid, BankTransaction> byAccount = transactions.ToLookup(static x => x.AccountId);

        return accounts.ConvertAll(account => new AppAccount(accountNames[account.Id])
        {
            Id = account.Id,
            Currency = account.Currency,
            StartingBalance = account.Balance?.Current - byAccount[account.Id].Sum(static x => x.Amount),
            Transactions = byAccount[account.Id]
                .OrderBy(static x => x.OccurredAt)
                .ThenBy(static x => x.Id)
                .Select(x => ToApp(x, byId, accountNames, tags))
                .ToList()
        });
    }

    /// <summary>
    /// One transaction. Only a transfer with both halves going is one to the other app, as it has to have both.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="going">Every transaction going, by id.</param>
    /// <param name="accountNames">The accounts' names by id.</param>
    /// <param name="tags">The tags' names by id.</param>
    private AppTransaction ToApp(BankTransaction transaction, Dictionary<Guid, BankTransaction> going,
        Dictionary<Guid, string> accountNames, Dictionary<Guid, string> tags)
    {
        BankTransaction? partner = PartnerOf(transaction, going);
        List<string> transactionTags = [];

        if (!transaction.IsSplit)
        {
            transactionTags = NamesOf(transaction.CustomClassificationIds, tags);
        }

        return new AppTransaction(transaction.OccurredAt.LocalDayIn(_timeProvider.LocalTimeZone),
            transaction.Description, transaction.Amount)
        {
            Id = transaction.Id,
            Payee = transaction.Metadata.MerchantName ?? transaction.Metadata.CounterPartyPreferredName,
            Currency = transaction.Currency,
            Tags = transactionTags,
            Note = transaction.Note,
            Parts = transaction.Splits
                .Select(x => new AppPart(x.Amount, TagName(x.TagId, tags), x.Note))
                .ToList(),
            TransferAccount = partner is null ? null : accountNames[partner.AccountId],
            PartnerId = partner?.Id
        };
    }

    /// <summary>
    /// The transfer's other half, null when it isn't one, or the two don't point at each other or cancel out.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="going">Every transaction going, by id.</param>
    private static BankTransaction? PartnerOf(BankTransaction transaction, Dictionary<Guid, BankTransaction> going)
    {
        if (transaction.Transfer is not { Decision: TransferDecision.Transfer, PartnerTransactionId: { } partnerId } ||
            !going.TryGetValue(partnerId, out BankTransaction? partner))
        {
            return null;
        }

        bool isPair = partner.Transfer is { Decision: TransferDecision.Transfer } &&
                      partner.Transfer.PartnerTransactionId == transaction.Id &&
                      partner.AccountId != transaction.AccountId &&
                      partner.Amount == -transaction.Amount;

        if (!isPair)
        {
            return null;
        }

        return partner;
    }

    /// <summary>
    /// The names of the user's tags and those others share with them, by id.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<Dictionary<Guid, string>> TagNamesAsync(FinanceTrackerContext context,
        CancellationToken cancellationToken)
    {
        List<Guid> shared = await Classification.TransactionTags.SharedWithAsync(context, _currentUser.UserId,
            cancellationToken);

        List<CustomClassification> tags = await context.CustomClassifications.AsNoTracking()
            .Where(x => x.UserId == _currentUser.UserId || shared.Contains(x.Id))
            .ToListAsync(cancellationToken);

        return tags.ToDictionary(static x => x.Id, static x => x.Tag);
    }

    /// <summary>
    /// The accounts' names by id, two with the same name told apart by a number, as the other apps go by name.
    /// </summary>
    /// <param name="accounts">The accounts.</param>
    private static Dictionary<Guid, string> Names(List<BankAccount> accounts)
    {
        Dictionary<Guid, string> names = [];
        HashSet<string> taken = new(StringComparer.OrdinalIgnoreCase);

        foreach (BankAccount account in accounts)
        {
            string name = account.DisplayName;
            int number = 1;

            while (!taken.Add(name))
            {
                number++;
                name = $"{account.DisplayName} ({number})";
            }

            names.Add(account.Id, name);
        }

        return names;
    }

    /// <summary>
    /// The names of those there still are.
    /// </summary>
    /// <param name="ids">Their ids.</param>
    /// <param name="names">Every name by id.</param>
    private static List<string> NamesOf(IEnumerable<Guid> ids, Dictionary<Guid, string> names) =>
        ids.Where(names.ContainsKey).Select(x => names[x]).ToList();

    /// <summary>
    /// A tag's name, null when there's none.
    /// </summary>
    /// <param name="tagId">The tag, null for none.</param>
    /// <param name="tags">The tags' names by id.</param>
    private static string? TagName(Guid? tagId, Dictionary<Guid, string> tags)
    {
        if (tagId is null)
        {
            return null;
        }

        return tags.GetValueOrDefault(tagId.Value);
    }
}
