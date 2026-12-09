using FinanceTracker.Infrastructure.Sharing;
using ContractAsset = FinanceTracker.Contracts.Assets.Asset;
using ContractAssetKind = FinanceTracker.Contracts.Assets.AssetKind;
using ContractAssetValue = FinanceTracker.Contracts.Assets.AssetValue;
using DomainAsset = FinanceTracker.Domain.Assets.Asset;
using DomainAssetKind = FinanceTracker.Domain.Assets.AssetKind;

namespace FinanceTracker.Infrastructure.Assets;

/// <summary>
/// Turns assets into what the API sends, and its kinds back.
/// </summary>
internal static class AssetMapper
{
    /// <summary>
    /// The asset as the API sends it.
    /// </summary>
    /// <param name="visible">The asset, and how the user sees it.</param>
    /// <param name="today">Today where the user is, to say whether its value is due an update.</param>
    public static ContractAsset ToContract(VisibleItem<DomainAsset> visible, DateOnly today)
    {
        DomainAsset asset = visible.Item;
        return new ContractAsset
        {
            Id = asset.Id,
            Name = asset.Name,
            Kind = ToContract(asset.Kind),
            Value = asset.Latest.Value,
            ValuedOn = asset.Latest.On,
            RemindEveryMonths = asset.RemindEveryMonths,
            UpdateDueOn = asset.UpdateDueOn,
            IsUpdateDue = asset.IsUpdateDue(today),
            SharedBy = visible.SharedBy,
            CanChange = visible.CanChange,
            Values = asset.Values.Select(static x => new ContractAssetValue { On = x.On, Value = x.Value }).ToList()
        };
    }

    /// <summary>
    /// The kind as the API sends it.
    /// </summary>
    /// <param name="kind">The kind.</param>
    public static ContractAssetKind ToContract(DomainAssetKind kind) => kind switch
    {
        DomainAssetKind.Property => ContractAssetKind.Property,
        DomainAssetKind.Pension => ContractAssetKind.Pension,
        DomainAssetKind.Investments => ContractAssetKind.Investments,
        DomainAssetKind.Vehicle => ContractAssetKind.Vehicle,
        DomainAssetKind.Cash => ContractAssetKind.Cash,
        DomainAssetKind.Other => ContractAssetKind.Other,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Not a kind of asset.")
    };

    /// <summary>
    /// The kind the API sent, as the domain has it.
    /// </summary>
    /// <param name="kind">The kind.</param>
    public static DomainAssetKind ToDomain(ContractAssetKind kind) => kind switch
    {
        ContractAssetKind.Property => DomainAssetKind.Property,
        ContractAssetKind.Pension => DomainAssetKind.Pension,
        ContractAssetKind.Investments => DomainAssetKind.Investments,
        ContractAssetKind.Vehicle => DomainAssetKind.Vehicle,
        ContractAssetKind.Cash => DomainAssetKind.Cash,
        ContractAssetKind.Other => DomainAssetKind.Other,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Not a kind of asset.")
    };
}
