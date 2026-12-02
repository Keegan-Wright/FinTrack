using System.ComponentModel;
using FinanceTracker.Contracts.Bills;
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
public sealed class RuleTools(IRulesService rulesService, IAccountReader accountReader,
    IClassificationService classificationService, IBillsService billsService, IDebtsService debtsService,
    PageLinks pageLinks)
{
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
    /// The names of what rules point at.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<RuleNames> NamesAsync(CancellationToken cancellationToken)
    {
        Dictionary<Guid, string> accounts = (await accountReader.GetAccountsAsync(cancellationToken))
            .ToDictionary(static x => x.Id, AccountLabel.For);
        Dictionary<Guid, string> tags = await TagNames.ReadAsync(classificationService, cancellationToken);
        Dictionary<Guid, string> bills = [];
        await foreach (Bill bill in billsService.GetBillsAsync(cancellationToken))
        {
            bills[bill.Id] = bill.Name;
        }

        Dictionary<Guid, string> debts = [];
        await foreach (Debt debt in debtsService.GetDebtsAsync(cancellationToken))
        {
            debts[debt.Id] = debt.Name;
        }

        return new RuleNames(accounts, tags, bills, debts);
    }
}
