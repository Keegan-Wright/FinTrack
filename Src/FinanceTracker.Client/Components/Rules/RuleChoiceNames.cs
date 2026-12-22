using FinanceTracker.Client.Components.Bills;
using FinanceTracker.Contracts.Assets;
using FinanceTracker.Contracts.Bills;
using FinanceTracker.Contracts.Classifications;
using FinanceTracker.Contracts.Debts;
using FinanceTracker.Contracts.HouseholdMember;
using FinanceTracker.Contracts.Rules;
using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Client.Components.Rules;

/// <summary>
/// What a rule's conditions and actions can name, by id, for the rule form. Someone else's rule names what it uses,
/// and offers only their tags shared with the user.
/// </summary>
public static class RuleChoiceNames
{
    /// <summary>
    /// The accounts a condition can name, the user's and those someone else's rule already names.
    /// </summary>
    /// <param name="accounts">The user's accounts.</param>
    /// <param name="shared">Someone else's rule being edited, null for the user's own.</param>
    public static IReadOnlyDictionary<Guid, string> Accounts(IEnumerable<TransactionAccountFilter>? accounts,
        Rule? shared)
    {
        Dictionary<Guid, string> names =
            (accounts ?? []).ToDictionary(static x => x.AccountId, static x => x.AccountName);

        foreach (RuleCondition condition in shared?.Conditions ?? [])
        {
            if (condition.Field == RuleField.Account && Guid.TryParse(condition.Value, out Guid accountId) &&
                shared!.Names.TryGetValue(accountId, out string? name))
            {
                names.TryAdd(accountId, name);
            }
        }

        return names;
    }

    /// <summary>
    /// The tags an action can add.
    /// </summary>
    /// <param name="tags">The user's own tags.</param>
    /// <param name="shared">Someone else's rule being edited, null for the user's own.</param>
    public static IReadOnlyDictionary<Guid, string> Tags(IEnumerable<Classification>? tags, Rule? shared)
    {
        if (shared is not null)
        {
            return shared.TagChoices;
        }

        return (tags ?? []).ToDictionary(static x => x.ClassificationId, static x => x.Tag ?? string.Empty);
    }

    /// <summary>
    /// The bills an action can pay.
    /// </summary>
    /// <param name="bills">The user's own bills.</param>
    /// <param name="shared">Someone else's rule being edited, null for the user's own.</param>
    public static IReadOnlyDictionary<Guid, string> Bills(IEnumerable<Bill>? bills, Rule? shared)
    {
        if (shared is not null)
        {
            return shared.BillChoices;
        }

        return (bills ?? []).ToDictionary(static x => x.Id, BillText.PickerLabel);
    }

    /// <summary>
    /// The debts an action can pay off.
    /// </summary>
    /// <param name="debts">The user's own debts.</param>
    /// <param name="shared">Someone else's rule being edited, null for the user's own.</param>
    public static IReadOnlyDictionary<Guid, string> Debts(IEnumerable<Debt>? debts, Rule? shared)
    {
        if (shared is not null)
        {
            return shared.DebtChoices;
        }

        return (debts ?? []).ToDictionary(static x => x.Id, static x => x.Name);
    }

    /// <summary>
    /// The assets an action can pay into.
    /// </summary>
    /// <param name="assets">The user's own assets.</param>
    /// <param name="shared">Someone else's rule being edited, null for the user's own.</param>
    public static IReadOnlyDictionary<Guid, string> Assets(IEnumerable<Asset>? assets, Rule? shared)
    {
        if (shared is not null)
        {
            return shared.AssetChoices;
        }

        return (assets ?? []).ToDictionary(static x => x.Id, static x => x.Name);
    }

    /// <summary>
    /// The household members a split part can be for. Someone else's rule keeps those it already splits with.
    /// </summary>
    /// <param name="members">The user's household.</param>
    /// <param name="shared">Someone else's rule being edited, null for the user's own.</param>
    public static IReadOnlyDictionary<Guid, string> Members(IEnumerable<HouseholdMember>? members, Rule? shared)
    {
        if (shared is not null)
        {
            return shared.Actions.Select(static x => x.HouseholdMemberId).OfType<Guid>().Distinct()
                .ToDictionary(static x => x, x => shared.Names.GetValueOrDefault(x, string.Empty));
        }

        // A split part for the user themselves is their own part, with no member
        return (members ?? []).Where(static x => !x.IsYou)
            .ToDictionary(static x => x.Id, static x => $"{x.FirstName} {x.LastName}");
    }

    /// <summary>
    /// Who a transaction can belong to, the user as "You". Someone else's rule keeps who it already says.
    /// </summary>
    /// <param name="members">The user's household.</param>
    /// <param name="shared">Someone else's rule being edited, null for the user's own.</param>
    public static IReadOnlyDictionary<Guid, string> BelongsTo(IEnumerable<HouseholdMember>? members, Rule? shared)
    {
        if (shared is not null)
        {
            return shared.Actions.Where(static x => x.Type == RuleActionType.BelongTo)
                .Select(static x => x.HouseholdMemberId).OfType<Guid>().Distinct()
                .ToDictionary(static x => x, x => shared.Names.GetValueOrDefault(x, string.Empty));
        }

        return (members ?? []).ToDictionary(static x => x.Id,
            static x => x.IsYou ? "You" : $"{x.FirstName} {x.LastName}");
    }
}
