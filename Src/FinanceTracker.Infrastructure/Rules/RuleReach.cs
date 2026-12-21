using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Places;
using FinanceTracker.Domain.Rules;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Infrastructure.Places;
using Microsoft.EntityFrameworkCore;
using DomainRule = FinanceTracker.Domain.Rules.Rule;

namespace FinanceTracker.Infrastructure.Rules;

/// <summary>
/// The rules that reach each transaction. Its owner's, and those of anyone allowed to change its account, through an
/// account shared with changes allowed or a joint account they're one of the two of. The same whoever's run it is, so
/// two people's runs come to the same decisions about a transaction both of their rules reach. Rules are untracked,
/// for reading.
/// </summary>
internal sealed class RuleReach
{
    private readonly ILookup<Guid, Guid> _othersByAccount;
    private readonly ILookup<Guid, DomainRule> _rulesByPerson;
    private readonly HashSet<Guid> _jointAccountIds;

    /// <param name="othersByAccount">Who else can change each account, by account.</param>
    /// <param name="rulesByPerson">Each person's enabled rules.</param>
    /// <param name="rules">Every rule that may run.</param>
    /// <param name="places">How each rule's owner names places.</param>
    /// <param name="jointAccountIds">The accounts that are a copy of a joint account.</param>
    private RuleReach(ILookup<Guid, Guid> othersByAccount, ILookup<Guid, DomainRule> rulesByPerson,
        IReadOnlyList<DomainRule> rules, PlaceBook places, HashSet<Guid> jointAccountIds)
    {
        _othersByAccount = othersByAccount;
        _rulesByPerson = rulesByPerson;
        _jointAccountIds = jointAccountIds;
        Rules = rules;
        Places = places;
    }

    /// <summary>
    /// Every enabled rule that reaches one of the transactions.
    /// </summary>
    public IReadOnlyList<DomainRule> Rules { get; }

    /// <summary>
    /// How each rule's owner names places, for rules that look at the place.
    /// </summary>
    public PlaceBook Places { get; }

    /// <summary>
    /// The enabled rules that reach <paramref name="transaction"/>.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    public List<DomainRule> RulesFor(BankTransaction transaction)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        List<DomainRule> rules = [.. _rulesByPerson[transaction.UserId]];

        foreach (Guid other in _othersByAccount[transaction.AccountId].Where(x => x != transaction.UserId))
        {
            rules.AddRange(_rulesByPerson[other]);
        }

        return rules;
    }

    /// <summary>
    /// What <paramref name="rules"/> would do to <paramref name="transaction"/>, the rules that reach it when not
    /// given.
    /// A split with parts for household members isn't made on a joint account, whose spending is already shared, as
    /// when splitting by hand.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="rules">The rules to run, those that reach it when null.</param>
    /// <param name="places">How each rule's owner names places, <see cref="Places"/> when null.</param>
    public RuleOutcome OutcomeFor(BankTransaction transaction, IReadOnlyList<DomainRule>? rules = null,
        PlaceBook? places = null)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        RuleOutcome outcome = RuleEvaluator.Evaluate(rules ?? RulesFor(transaction), transaction, places ?? Places);

        bool forSomeone = outcome.Split?.Parts.Any(static x => x.HouseholdMemberId is not null) == true;

        if (forSomeone && _jointAccountIds.Contains(transaction.AccountId))
        {
            return outcome with { Split = null };
        }

        return outcome;
    }

    /// <summary>
    /// Whether <paramref name="userId"/>'s rules reach <paramref name="transaction"/>. It's theirs, or they're allowed
    /// to change its account.
    /// </summary>
    /// <param name="userId">The user.</param>
    /// <param name="transaction">The transaction.</param>
    public bool Reaches(Guid userId, BankTransaction transaction)
    {
        ArgumentNullException.ThrowIfNull(transaction);

        return transaction.UserId == userId || _othersByAccount[transaction.AccountId].Contains(userId);
    }

    /// <summary>
    /// Whose rule <paramref name="ruleId"/> is, among <see cref="Rules"/>.
    /// </summary>
    /// <param name="ruleId">The rule.</param>
    public Guid? OwnerOf(Guid ruleId) => Rules.FirstOrDefault(x => x.Id == ruleId)?.UserId;

    /// <summary>
    /// The rules that reach <paramref name="transactions"/>.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="transactions">The transactions.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<RuleReach> ForAsync(FinanceTrackerContext context,
        IReadOnlyCollection<BankTransaction> transactions, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(transactions);

        List<Guid> accountIds = transactions.Select(static x => x.AccountId).Distinct().ToList();
        List<(Guid AccountId, Guid Other)> others = [];
        others.AddRange(await ChangingThroughSharesAsync(context, accountIds, cancellationToken));
        others.AddRange(await ChangingThroughJointAccountsAsync(context, accountIds, cancellationToken));

        List<Guid> people = transactions.Select(static x => x.UserId)
            .Concat(others.Select(static x => x.Other))
            .Distinct()
            .ToList();

        // Whether a rule is on is encrypted, so it's checked once they're read
        List<DomainRule> rules = (await context.Rules.AsNoTracking()
                .Where(x => people.Contains(x.UserId))
                .ToListAsync(cancellationToken))
            .Where(static x => x.IsEnabled)
            .ToList();

        var joints = await context.JointAccounts.AsNoTracking()
            .Where(x => accountIds.Contains(x.ShownAccountId) || accountIds.Contains(x.HiddenAccountId))
            .Select(static x => new { x.ShownAccountId, x.HiddenAccountId })
            .ToListAsync(cancellationToken);

        HashSet<Guid> jointAccountIds =
            [.. joints.Select(static x => x.ShownAccountId), .. joints.Select(static x => x.HiddenAccountId)];

        return new RuleReach(others.ToLookup(static x => x.AccountId, static x => x.Other),
            rules.ToLookup(static x => x.UserId), rules, await PlaceBooks.ForAsync(context, people, cancellationToken),
            jointAccountIds);
    }

    /// <summary>
    /// The other person in each accepted link sharing one of <paramref name="accountIds"/> with changes allowed, while
    /// the account is still its sharer's.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="accountIds">The accounts.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<List<(Guid AccountId, Guid Other)>> ChangingThroughSharesAsync(
        FinanceTrackerContext context, List<Guid> accountIds, CancellationToken cancellationToken)
    {
        var shared = await (
                from share in context.Shares
                join link in context.UserLinks on share.LinkId equals link.Id
                join account in context.BankAccounts on share.ItemId equals account.Id
                where share.ItemType == ShareItemType.BankAccount
                      && share.Mode == ShareMode.AllowChanges
                      && link.Status == UserLinkStatus.Accepted
                      && account.UserId == share.UserId
                      && accountIds.Contains(account.Id)
                select new { AccountId = account.Id, SharedBy = share.UserId, link.UserId, link.InviteeId })
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return shared.Select(static x => (x.AccountId, x.SharedBy == x.UserId ? x.InviteeId : x.UserId)).ToList();
    }

    /// <summary>
    /// For each of <paramref name="accountIds"/> that's a copy of a merged joint account, the other copy's owner. Both
    /// change the shown copy, and the hidden copy stands in for it when it fills a gap.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="accountIds">The accounts.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<List<(Guid AccountId, Guid Other)>> ChangingThroughJointAccountsAsync(
        FinanceTrackerContext context, List<Guid> accountIds, CancellationToken cancellationToken)
    {
        var joints = await (
                from joint in context.JointAccounts
                join link in context.UserLinks on joint.LinkId equals link.Id
                join shown in context.BankAccounts on joint.ShownAccountId equals shown.Id
                join hidden in context.BankAccounts on joint.HiddenAccountId equals hidden.Id
                where link.Status == UserLinkStatus.Accepted
                      && (accountIds.Contains(shown.Id) || accountIds.Contains(hidden.Id))
                select new
                {
                    ShownId = shown.Id, ShownOwner = shown.UserId, HiddenId = hidden.Id,
                    HiddenOwner = hidden.UserId
                })
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return
        [
            .. joints.Select(static x => (x.ShownId, x.HiddenOwner)),
            .. joints.Select(static x => (x.HiddenId, x.ShownOwner))
        ];
    }
}
