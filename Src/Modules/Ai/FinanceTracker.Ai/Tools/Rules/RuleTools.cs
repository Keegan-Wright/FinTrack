using System.ComponentModel;
using FinanceTracker.Contracts.Bills;
using FinanceTracker.Contracts.Classifications;
using FinanceTracker.Contracts.Debts;
using FinanceTracker.Contracts.Rules;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Infrastructure.Common.Accounts;

namespace FinanceTracker.Ai.Tools.Rules;

/// <summary>
/// Tools for the user's rules.
/// </summary>
/// <param name="rulesService">Reads the rules, the same as the rules page.</param>
/// <param name="accountReader">Reads the accounts.</param>
/// <param name="classificationService">Reads the tags.</param>
/// <param name="billsService">Reads the bills.</param>
/// <param name="debtsService">Reads the debts.</param>
/// <param name="pageLinks">Makes the links to the pages its results can be checked on.</param>
/// <param name="timeProvider">Gives the install's time zone, for the days transactions happened.</param>
public sealed class RuleTools(IRulesService rulesService, IAccountReader accountReader,
    IClassificationService classificationService, IBillsService billsService, IDebtsService debtsService,
    PageLinks pageLinks, TimeProvider timeProvider)
{
    /// <summary>
    /// How many of the transactions a drafted rule would change are shown.
    /// </summary>
    private const int DraftExamples = 5;

    /// <summary>
    /// Goes with a drafted rule.
    /// </summary>
    private const string DraftNote =
        "Nothing is saved. The user opens the link to check the rule and what it matches in the rule editor, and " +
        "saves it there if they want it. Saved, it runs on transactions from the next sync, and the editor can " +
        "apply it to those they have already.";

    /// <summary>
    /// Goes with the rules.
    /// </summary>
    private const string HowRulesWork =
        "Rules run in order on each transaction. Every matching rule's tags are added, but the first to say whether " +
        "it's a transfer, or which bill or debt it pays, wins. You can't change them. " + ToolText.FromPeople;

    /// <summary>
    /// The user's rules.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    [AiTool("get_rules")]
    [Description("Lists the user's rules, which tag and sort transactions automatically, in the order they run: what " +
        "each looks for, what it does and whether it's on.")]
    public async Task<RuleList> GetRulesAsync(CancellationToken cancellationToken = default)
    {
        RuleReader reader = new(await NamesAsync(cancellationToken));
        List<RuleFound> rules = [];
        int position = 0;
        await foreach (Rule rule in rulesService.GetRulesAsync(cancellationToken))
        {
            if (rule.SharedBy is null)
            {
                position++;
                rules.Add(reader.Read(rule, position));
            }
            else
            {
                rules.Add(reader.Read(rule, null));
            }
        }

        return new RuleList(rules.Take(ToolText.MostRows).ToList(), rules.Count > ToolText.MostRows,
            rules.Count == 0 ? ToolText.NoneKept("rules") : HowRulesWork, pageLinks.For(ToolLinks.Rules));
    }

    /// <summary>
    /// A rule drafted from what the user asked for, opened in the rule editor for them to check and save.
    /// </summary>
    /// <param name="conditions">What it looks for.</param>
    /// <param name="addTags">The tags to add, by name.</param>
    /// <param name="transfer">Whether to mark what matches as transfers.</param>
    /// <param name="payBill">The bill it pays, by name.</param>
    /// <param name="payDebt">The debt it pays off, by name.</param>
    /// <param name="note">The note to give.</param>
    /// <param name="matchAny">Whether any condition is enough.</param>
    /// <param name="name">The rule's name.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    [AiTool("draft_rule")]
    [Description("Drafts a rule, which tags and sorts transactions automatically, from what the user asks for, " +
        "e.g. tag anything from a shop as Groceries. Nothing is saved, the result links to the rule editor with the " +
        "rule filled in for the user to check and save. Says how many of their transactions it would change.")]
    public async Task<object> DraftRuleAsync(
        [Description("What the rule looks for, at least one.")] List<DraftCondition> conditions,
        [Description("The tags it adds, by name from list_tags. Leave out for none.")] List<string>? addTags = null,
        [Description("True to mark what matches as transfers between the user's own accounts, false as not " +
            "transfers. Leave out to leave that alone.")] bool? transfer = null,
        [Description("The bill it pays, by name from get_bills. Leave out for none.")] string? payBill = null,
        [Description("The debt it pays off, by name from get_debts. Leave out for none.")] string? payDebt = null,
        [Description("A note it gives each transaction. Leave out for none.")] string? note = null,
        [Description("True when any one condition is enough, rather than all of them.")] bool matchAny = false,
        [Description("The rule's name. Leave out to name it after what it looks for.")] string? name = null,
        CancellationToken cancellationToken = default)
    {
        RuleNames names = await NamesAsync(cancellationToken, ownOnly: true);
        RuleAsked asked = new(conditions, addTags ?? [], transfer, payBill, payDebt, note, matchAny, name);
        object built = new RuleDraftBuilder(names).Build(asked);
        if (built is not SaveRule draft)
        {
            return built;
        }

        RulePreview preview = await rulesService.PreviewRuleAsync(null, draft, cancellationToken);
        List<RuleDraftMatch> examples = preview.Changes
            .Take(DraftExamples)
            .Select(x => new RuleDraftMatch(LocalDay.Of(timeProvider, x.TransactionTime), x.Description, x.Amount))
            .ToList();
        RuleFound described = new RuleReader(names).Read(AsRule(draft), null);
        string link = pageLinks.For($"{ToolLinks.NewRule}?{RuleDraftLink.Parameter}={RuleDraftLink.Write(draft)}");
        return new RuleDrafted(described, preview.Changed, preview.LeftAlone, examples, DraftNote, link,
            "Check and save the rule");
    }

    /// <summary>
    /// A draft as a rule, for <see cref="RuleReader"/>.
    /// </summary>
    /// <param name="draft">The draft.</param>
    private static Rule AsRule(SaveRule draft) => new()
    {
        Name = draft.Name,
        IsEnabled = draft.IsEnabled,
        MatchMode = draft.MatchMode,
        StopProcessing = draft.StopProcessing,
        Conditions = draft.Conditions,
        Actions = draft.Actions
    };

    /// <summary>
    /// The names of what rules point at.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <param name="ownOnly">Only the user's own tags, bills and debts, those a rule they make can use. Otherwise
    /// those shared with them too, which rules shared with them can use.</param>
    private async Task<RuleNames> NamesAsync(CancellationToken cancellationToken, bool ownOnly = false)
    {
        Dictionary<Guid, string> accounts = (await accountReader.GetAccountsAsync(cancellationToken))
            .ToDictionary(static x => x.Id, AccountLabel.For);
        Dictionary<Guid, string> tags = [];
        await foreach (Classification tag in classificationService.GetAllCustomClassificationsAsync(cancellationToken))
        {
            if (!ownOnly || tag.SharedBy is null)
            {
                tags[tag.ClassificationId] = tag.Tag ?? string.Empty;
            }
        }

        Dictionary<Guid, string> bills = [];
        await foreach (Bill bill in billsService.GetBillsAsync(cancellationToken))
        {
            if (!ownOnly || bill.SharedBy is null)
            {
                bills[bill.Id] = bill.Name;
            }
        }

        Dictionary<Guid, string> debts = [];
        await foreach (Debt debt in debtsService.GetDebtsAsync(cancellationToken))
        {
            if (!ownOnly || debt.SharedBy is null)
            {
                debts[debt.Id] = debt.Name;
            }
        }

        return new RuleNames(accounts, tags, bills, debts);
    }
}
