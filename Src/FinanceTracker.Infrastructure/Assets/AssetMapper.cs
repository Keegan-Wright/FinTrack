using FinanceTracker.Contracts.Assets;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Infrastructure.Debts;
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
    /// <param name="valued">The asset, how the user sees it and what its linked transactions moved.</param>
    /// <param name="today">Today where the user is, for what it's worth now and whether it's due a new value.</param>
    /// <param name="payments">Its linked transactions the user sees, latest first.</param>
    /// <param name="userId">Who's looking, whose own payday lines are listed.</param>
    /// <param name="runningCosts">What it costs to own.</param>
    /// <param name="isInView">Whether it shows in the user's chosen view.</param>
    public static ContractAsset ToContract(ValuedAsset valued, DateOnly today, List<AssetPaymentItem> payments,
        Guid userId, AssetRunningCosts runningCosts, bool isInView = true)
    {
        DomainAsset asset = valued.Asset;

        return new ContractAsset
        {
            Id = asset.Id,
            Name = asset.Name,
            Kind = ToContract(asset.Kind),
            Value = valued.ValueOn(today) ?? asset.Latest.Value,
            ValuedOn = asset.Latest.On,
            RemindEveryMonths = asset.RemindEveryMonths,
            UpdateDueOn = asset.UpdateDueOn,
            IsUpdateDue = asset.IsUpdateDue(today),
            SharedBy = valued.Visible.SharedBy,
            CanChange = valued.Visible.CanChange,
            BelongsToHouseholdMemberId = asset.BelongsToHouseholdMemberId,
            IsInView = isInView,
            OwnedSince = asset.OwnedSince,
            AddedEachMonth = asset.AddedEachMonth,
            RunningCosts = runningCosts,
            IsIsa = asset.IsIsa,
            IsaPaidElsewhere = [.. asset.IsaPaidElsewhere
                .OrderBy(static x => x.StartYear)
                .Select(static x => new AssetIsaPaidElsewhere { StartYear = x.StartYear, Amount = x.Amount })],
            Values = asset.Values.Select(static x => new ContractAssetValue { On = x.On, Value = x.Value }).ToList(),
            History = History(valued, today),
            Payments = payments,
            PaydayPayments = [.. valued.PaydayPayments
                .Where(x => x.UserId == userId)
                .OrderByDescending(static x => x.Line.DoneOn)
                .Select(static x => new AssetPaydayItem
                {
                    Name = x.Line.Name ?? string.Empty, Amount = x.Line.Given, On = x.Line.DoneOn!.Value
                })]
        };
    }

    /// <summary>
    /// A linked transaction as the API sends it.
    /// </summary>
    /// <param name="payment">The transaction.</param>
    /// <param name="accountName">Its account's name.</param>
    /// <param name="ruleName">The rule that linked it, null when none did.</param>
    public static AssetPaymentItem ToItem(BankTransaction payment, string accountName, string? ruleName) => new()
    {
        TransactionId = payment.Id,
        Description = payment.Description,
        AccountName = accountName,
        Amount = -payment.Amount,
        PaidAt = payment.OccurredAt,
        DecidedBy = DebtMapper.DecidedBy(payment.AssetPayment!.Source),
        RuleName = ruleName
    };

    /// <summary>
    /// What it was worth each day that changed up to <paramref name="today"/>, oldest first.
    /// </summary>
    /// <param name="valued">The asset and what its linked transactions moved.</param>
    /// <param name="today">Today where the user is.</param>
    private static List<ContractAssetValue> History(ValuedAsset valued, DateOnly today)
    {
        List<ContractAssetValue> history = [];

        foreach (DateOnly day in valued.ChangedOn().Where(x => x <= today))
        {
            if (valued.ValueOn(day) is { } value)
            {
                history.Add(new ContractAssetValue { On = day, Value = value });
            }
        }

        return history;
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
