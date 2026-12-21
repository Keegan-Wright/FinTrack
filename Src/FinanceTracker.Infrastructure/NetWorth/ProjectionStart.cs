using FinanceTracker.Domain.Assets;
using FinanceTracker.Domain.Debts;
using FinanceTracker.Domain.NetWorth.Projections;

namespace FinanceTracker.Infrastructure.NetWorth;

/// <summary>
/// Builds what a projection starts from out of the latest net worth, so both agree today. Accounts and cards are
/// cash, but an account a debt is linked to is that debt. Lines in another currency are left out, as net worth
/// doesn't count them.
/// </summary>
internal static class ProjectionStart
{
    /// <summary>
    /// What the projection starts from.
    /// </summary>
    /// <param name="lines">The latest net worth's lines.</param>
    /// <param name="linkedDebts">The user's own debts in view that are linked to an account.</param>
    /// <param name="monthlySaving">What's saved a month, in today's money.</param>
    public static ProjectionInputs Build(IReadOnlyList<NetWorthLine> lines, IReadOnlyList<Debt> linkedDebts,
        decimal monthlySaving)
    {
        List<NetWorthLine> counted = lines.Where(static x => x.Item.Currency is null).ToList();

        HashSet<Guid> homeIds = counted
            .Where(static x => x.Asset?.Asset.Kind == AssetKind.Property)
            .Select(static x => x.Asset!.Asset.Id)
            .ToHashSet();

        Dictionary<Guid, Debt> debtsByAccount = linkedDebts.ToDictionary(static x => x.AccountId!.Value);

        decimal cash = 0;
        List<ProjectedAsset> assets = [];
        List<ProjectedDebt> debts = [];

        foreach (NetWorthLine line in counted)
        {
            decimal amount = line.Item.Amount;

            if (line.AccountId is { } accountId)
            {
                // A loan's account owes the debt, a card in credit is cash however it's linked
                if (debtsByAccount.TryGetValue(accountId, out Debt? linked) && amount < 0)
                {
                    debts.Add(Projected(linked.Name, linked, -amount, homeIds));
                    continue;
                }

                cash += amount;
                continue;
            }

            if (line.Debt is { } debt)
            {
                debts.Add(Projected(line.Item.Name, debt, -amount, homeIds));
                continue;
            }

            if (line.Asset is { } valued)
            {
                Asset asset = valued.Asset;

                assets.Add(new ProjectedAsset(asset.Kind, amount, asset.AddedEachMonth ?? 0,
                    asset.Kind == AssetKind.Property));
            }
        }

        return new ProjectionInputs(cash, assets, debts, monthlySaving);
    }

    /// <summary>
    /// A debt as the projection carries it forward.
    /// </summary>
    /// <param name="name">Its name as net worth shows it.</param>
    /// <param name="debt">The debt.</param>
    /// <param name="owed">What's owed today.</param>
    /// <param name="homeIds">The properties counted, a mortgage on one of them being on the home.</param>
    private static ProjectedDebt Projected(string name, Debt debt, decimal owed, HashSet<Guid> homeIds)
    {
        bool isOnHome = debt.IsMortgage && debt.PropertyId is { } propertyId && homeIds.Contains(propertyId);

        return new ProjectedDebt(name, owed, debt.InterestRate, debt.MonthlyPayment, isOnHome);
    }
}
