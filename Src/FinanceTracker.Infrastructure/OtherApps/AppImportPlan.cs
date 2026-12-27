using FinanceTracker.Contracts.Imports;
using FinanceTracker.Contracts.OtherApps;
using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Domain.Classifications;
using FinanceTracker.Domain.Imports;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Rules;
using FinanceTracker.Infrastructure.Imports;

namespace FinanceTracker.Infrastructure.OtherApps;

/// <summary>
/// Everything bringing another app's export over makes and changes, worked out whole before any of it is saved. A
/// preview is what it holds, and importing saves it.
/// </summary>
internal sealed class AppImportPlan
{
    private const string AlreadyHere = "You already have one with this name";

    private readonly AppData _data;
    private readonly Guid _userId;
    private readonly DateTime _now;
    private readonly TimeZoneInfo _timeZone;
    private readonly AppTagBook _tags;
    private readonly Dictionary<string, Guid> _accountIds = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<AppImportAccount> _accounts = [];
    private readonly List<AppImportBudget> _budgets = [];
    private readonly List<AppLeftOut> _budgetsLeftOut;
    private readonly List<AppImportRule> _rules = [];
    private readonly List<AppLeftOut> _rulesLeftOut;

    /// <param name="data">The export.</param>
    /// <param name="userId">The user.</param>
    /// <param name="tags">The user's tags.</param>
    /// <param name="accountIds">The user's account each of the export's goes into, in its order, null for one left
    /// out.</param>
    /// <param name="now">Now, in UTC.</param>
    /// <param name="timeZone">Where the user is.</param>
    public AppImportPlan(AppData data, Guid userId, List<CustomClassification> tags, List<Guid?> accountIds,
        DateTime now, TimeZoneInfo timeZone)
    {
        _data = data;
        _userId = userId;
        _now = now;
        _timeZone = timeZone;
        _budgetsLeftOut = [.. data.BudgetsLeftOut];
        _rulesLeftOut = [.. data.RulesLeftOut];

        IEnumerable<string> names = data.Accounts
            .SelectMany(static x => x.Transactions)
            .SelectMany(static x => x.AllTags)
            .Concat(data.Budgets.SelectMany(static x => x.Tags))
            .Concat(data.Rules.SelectMany(static x => x.Actions)
                .Where(static x => x.Type == RuleActionType.AddTag)
                .Select(static x => x.Text!));

        _tags = new AppTagBook(userId, tags, names);

        for (int index = 0; index < data.Accounts.Count; index++)
        {
            if (accountIds[index] is { } accountId)
            {
                _accountIds[data.Accounts[index].Name] = accountId;
            }
        }
    }

    /// <summary>
    /// The tags to make.
    /// </summary>
    public IReadOnlyList<CustomClassification> NewTags => _tags.Made;

    /// <summary>
    /// The transactions coming in.
    /// </summary>
    public List<BankTransaction> NewTransactions { get; } = [];

    /// <summary>
    /// An import for each account something comes into, so each can be undone.
    /// </summary>
    public List<TransactionImport> Imports { get; } = [];

    /// <summary>
    /// The budgets to make.
    /// </summary>
    public List<Budget> NewBudgets { get; } = [];

    /// <summary>
    /// The rules to make.
    /// </summary>
    public List<Rule> NewRules { get; } = [];

    /// <summary>
    /// How many transactions already here get the export's tags, split or note.
    /// </summary>
    public int TaggedCount => _accounts.Sum(static x => x.TaggedCount);

    /// <summary>
    /// Whether there's nothing to save.
    /// </summary>
    public bool IsEmpty =>
        NewTransactions.Count == 0 && TaggedCount == 0 && NewBudgets.Count == 0 && NewRules.Count == 0;

    /// <summary>
    /// Leaves out one of the export's accounts.
    /// </summary>
    /// <param name="from">The account.</param>
    public void LeaveOut(AppAccount from) => _accounts.Add(Describe(from, null));

    /// <summary>
    /// Brings one of the export's accounts into one of the user's. Those already there take its tags, split and note
    /// when they have none of the user's own, and the rest are made.
    /// </summary>
    /// <param name="from">The export's account.</param>
    /// <param name="into">The user's.</param>
    /// <param name="rows">Its transactions as import rows, matched to those already there.</param>
    /// <param name="existing">Those already there that matched, by id.</param>
    /// <param name="fileName">What the export is called.</param>
    /// <param name="includePossible">Whether to make those possibly there too.</param>
    public void Add(AppAccount from, BankAccount into, List<ImportRow> rows,
        Dictionary<Guid, BankTransaction> existing, string fileName, bool includePossible)
    {
        ArgumentNullException.ThrowIfNull(rows);

        List<string> rowIds = ImportRowIds.For(rows);

        List<int> coming = Enumerable.Range(0, rows.Count)
            .Where(x => rows[x].Match is null ||
                        (includePossible && rows[x].Match!.Kind == ImportMatchKind.Possible))
            .ToList();

        if (coming.Count > 0)
        {
            TransactionImport import = TransactionImport.Record(into, fileName, coming.Min(x => rows[x].Date),
                coming.Max(x => rows[x].Date), coming.Count, null);

            Imports.Add(import);

            foreach (int index in coming)
            {
                NewTransactions.Add(Make(from.Transactions[index], rowIds[index], into, import));
            }
        }

        int tagged = 0;

        for (int index = 0; index < rows.Count; index++)
        {
            if (rows[index].Match is { Kind: not ImportMatchKind.Possible } match &&
                Annotate(existing[match.TransactionId], from.Transactions[index]))
            {
                tagged++;
            }
        }

        AppImportAccount described = Describe(from, into);
        described.NewCount = rows.Count(static x => x.Match is null);
        described.PossiblyHereCount = rows.Count(static x => x.Match is { Kind: ImportMatchKind.Possible });
        described.AlreadyHereCount = rows.Count - described.NewCount - described.PossiblyHereCount;
        described.TaggedCount = tagged;
        _accounts.Add(described);
    }

    /// <summary>
    /// Makes the export's budgets, from this month, except those the user has one named the same as.
    /// </summary>
    /// <param name="existing">The names of the user's budgets.</param>
    /// <param name="isWanted">Whether they're to be saved, rather than only shown.</param>
    public void AddBudgets(IEnumerable<string> existing, bool isWanted)
    {
        HashSet<string> taken = new(existing.Select(static x => x.Trim()), StringComparer.OrdinalIgnoreCase);
        int tagsBefore = _tags.Made.Count;

        foreach (AppBudget budget in _data.Budgets)
        {
            if (!taken.Add(budget.Name.Trim()))
            {
                _budgetsLeftOut.Add(new AppLeftOut { Name = budget.Name, Reason = AlreadyHere });
                continue;
            }

            List<Guid> tagIds = _tags.Get(budget.Tags).ConvertAll(static x => x.Id);

            if (tagIds.Count == 0)
            {
                _budgetsLeftOut.Add(new AppLeftOut { Name = budget.Name, Reason = "Its name can't be a tag" });
                continue;
            }

            NewBudgets.Add(new Budget(_userId, budget.Name, tagIds, [], budget.MonthlyLimit, budget.Limits[^1].Month,
                budget.Rollover));

            _budgets.Add(new AppImportBudget { Name = budget.Name, MonthlyLimit = budget.MonthlyLimit });
        }

        if (!isWanted)
        {
            NewBudgets.Clear();
            _tags.KeepFirst(tagsBefore);
        }
    }

    /// <summary>
    /// Makes the export's rules after the user's own, except those the user has one named the same as.
    /// </summary>
    /// <param name="existing">The names of the user's rules.</param>
    /// <param name="firstOrder">Where the first one runs.</param>
    /// <param name="isWanted">Whether they're to be saved, rather than only shown.</param>
    public void AddRules(IEnumerable<string> existing, int firstOrder, bool isWanted)
    {
        HashSet<string> taken = new(existing.Select(static x => x.Trim()), StringComparer.OrdinalIgnoreCase);
        int tagsBefore = _tags.Made.Count;

        foreach (AppRule rule in _data.Rules)
        {
            if (!taken.Add(rule.Name.Trim()))
            {
                _rulesLeftOut.Add(new AppLeftOut { Name = rule.Name, Reason = AlreadyHere });
                continue;
            }

            if (rule.Conditions.Exists(x => x.Field == RuleField.Account && !_accountIds.ContainsKey(x.Value)))
            {
                _rulesLeftOut.Add(new AppLeftOut
                {
                    Name = rule.Name, Reason = "It's about an account that isn't coming over"
                });

                continue;
            }

            int tagsBeforeRule = _tags.Made.Count;

            try
            {
                NewRules.Add(Make(rule, firstOrder + NewRules.Count));
                _rules.Add(new AppImportRule { Name = rule.Name, Without = rule.Without });
            }
            catch (ArgumentException)
            {
                // e.g. a pattern .NET can't read
                _tags.KeepFirst(tagsBeforeRule);

                _rulesLeftOut.Add(new AppLeftOut
                {
                    Name = rule.Name, Reason = "It has something FinTrack's rules can't read"
                });
            }
        }

        if (!isWanted)
        {
            NewRules.Clear();
            _tags.KeepFirst(tagsBefore);
        }
    }

    /// <summary>
    /// What it would do, as the API returns it.
    /// </summary>
    public AppImportPreview ToPreview() => new()
    {
        App = _data.App,
        Accounts = _accounts,
        NewTags = _tags.Made.Select(static x => x.Tag).Order(StringComparer.CurrentCultureIgnoreCase).ToList(),
        Budgets = _budgets,
        BudgetsLeftOut = _budgetsLeftOut,
        Rules = _rules,
        RulesLeftOut = _rulesLeftOut,
        TransactionsLeftOut = _data.TransactionsLeftOut.Take(AppImportPreview.MaxLeftOut).ToList(),
        TransactionsLeftOutCount = _data.TransactionsLeftOut.Count,
        DateFormat = _data.DateFormat,
        DateFormats = _data.DateFormats
    };

    /// <summary>
    /// A new transaction. One that moved money to an account that isn't coming over is still a transfer, which
    /// FinTrack couldn't tell from its own accounts.
    /// </summary>
    /// <param name="from">The export's.</param>
    /// <param name="rowId">Its id, so it's known if the export comes again.</param>
    /// <param name="into">The account it goes into.</param>
    /// <param name="import">Its import.</param>
    private BankTransaction Make(AppTransaction from, string rowId, BankAccount into, TransactionImport import)
    {
        BankTransaction transaction = BankTransaction.FromImport(into, import, rowId, from.Date, from.Description,
            from.Amount, null, _timeZone);

        Annotate(transaction, from);

        if (from.TransferAccount is not null && !_accountIds.ContainsKey(from.TransferAccount))
        {
            transaction.MarkAsTransfer(_now);
        }

        return transaction;
    }

    /// <summary>
    /// Gives a transaction the export's tags or split and its note, leaving what the user has set alone.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="from">The export's.</param>
    /// <returns>Whether it changed.</returns>
    private bool Annotate(BankTransaction transaction, AppTransaction from)
    {
        bool changed = false;

        if (!transaction.TagsSetByUser && !transaction.IsSplit)
        {
            changed = Tag(transaction, from);
        }

        string? note = ShortNote(from.Note);

        if (note is not null && transaction.Note is null && !transaction.NoteSetByUser)
        {
            changed |= transaction.ChangeNote(note);
        }

        return changed;
    }

    /// <summary>
    /// Splits a transaction as the export has it, or tags it.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="from">The export's.</param>
    /// <returns>Whether it changed.</returns>
    private bool Tag(BankTransaction transaction, AppTransaction from)
    {
        if (CanSplit(transaction, from.Parts))
        {
            List<CustomClassification> tags = _tags.Get(from.AllTags);

            List<TransactionSplit> parts = from.Parts.ConvertAll(x =>
                new TransactionSplit(x.Amount, x.Tag is null ? null : _tags.Get(x.Tag)?.Id, ShortNote(x.Note)));

            transaction.Split(parts, tags, _userId);

            return true;
        }

        List<CustomClassification> missing = _tags.Get(from.AllTags)
            .Where(x => !transaction.CustomClassificationIds.Contains(x.Id))
            .ToList();

        foreach (CustomClassification tag in missing)
        {
            transaction.Classify(tag, _userId);
        }

        return missing.Count > 0;
    }

    /// <summary>
    /// Whether a transaction can be split into the export's parts. FinTrack's go the same way as the whole and add up
    /// to it, where other apps' can go both ways.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="parts">The parts.</param>
    private static bool CanSplit(BankTransaction transaction, List<AppPart> parts) =>
        parts.Count > 1 && !transaction.IsPending && parts.Sum(static x => x.Amount) == transaction.Amount &&
        parts.TrueForAll(x => x.Amount != 0 && Math.Sign(x.Amount) == Math.Sign(transaction.Amount));

    /// <summary>
    /// A note cut to the longest FinTrack keeps, null for none.
    /// </summary>
    /// <param name="note">The note.</param>
    private static string? ShortNote(string? note)
    {
        if (string.IsNullOrWhiteSpace(note))
        {
            return null;
        }

        string trimmed = note.Trim();

        if (trimmed.Length <= BankTransaction.MaxNoteLength)
        {
            return trimmed;
        }

        return trimmed[..BankTransaction.MaxNoteLength].Trim();
    }

    /// <summary>
    /// A new rule.
    /// </summary>
    /// <param name="from">The export's.</param>
    /// <param name="order">Where it runs.</param>
    /// <exception cref="ArgumentException">FinTrack's rules can't take it.</exception>
    private Rule Make(AppRule from, int order)
    {
        Rule rule = new(_userId, from.Name, order, from.MatchMode, from.Conditions.Select(ToCondition).ToList(),
            from.Actions.Select(ToAction).Distinct().ToList());

        rule.StopProcessingAfterMatch(from.StopProcessing);

        if (!from.IsEnabled)
        {
            rule.Disable();
        }

        return rule;
    }

    /// <summary>
    /// A condition, an account's name turned into the user's account it goes into.
    /// </summary>
    /// <param name="condition">The export's.</param>
    private RuleCondition ToCondition(AppRuleCondition condition)
    {
        string value = condition.Value;

        if (condition.Field == RuleField.Account)
        {
            value = _accountIds[condition.Value].ToString();
        }

        return new RuleCondition(condition.Field, condition.Operator, value, condition.SecondValue,
            condition.IgnoreCase);
    }

    /// <summary>
    /// An action, its tag made when the user hasn't got it.
    /// </summary>
    /// <param name="action">The export's.</param>
    private RuleAction ToAction(AppRuleAction action)
    {
        switch (action.Type)
        {
            case RuleActionType.AddTag:
                CustomClassification tag = _tags.Get(action.Text!) ??
                                           throw new ArgumentException("Its tag has no name.", nameof(action));

                return RuleAction.AddTag(tag);
            case RuleActionType.AddNote:
                return RuleAction.AddNote(action.Text!);
            default:
                return RuleAction.MarkAsTransfer();
        }
    }

    /// <summary>
    /// One of the export's accounts as the API returns it.
    /// </summary>
    /// <param name="from">The account.</param>
    /// <param name="into">The user's account it goes into, null when it's left out.</param>
    private static AppImportAccount Describe(AppAccount from, BankAccount? into)
    {
        List<AppTransaction> transactions = from.Transactions;

        return new AppImportAccount
        {
            Name = from.Name,
            TransactionCount = transactions.Count,
            From = transactions.Count > 0 ? transactions.Min(static x => x.Date) : null,
            To = transactions.Count > 0 ? transactions.Max(static x => x.Date) : null,
            AccountId = into?.Id,
            OtherCurrency = into is null ? null : OtherCurrency(transactions, into.Currency)
        };
    }

    /// <summary>
    /// A currency the transactions are in that isn't the account's, null for none.
    /// </summary>
    /// <param name="transactions">The transactions.</param>
    /// <param name="currency">The account's currency.</param>
    private static string? OtherCurrency(List<AppTransaction> transactions, string currency) =>
        transactions
            .Select(static x => x.Currency)
            .FirstOrDefault(x => x is not null && !string.Equals(x, currency, StringComparison.OrdinalIgnoreCase))
            ?.ToUpperInvariant();
}
