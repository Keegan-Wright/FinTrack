using FinanceTracker.Contracts.Assets;
using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Infrastructure.Debts;
using FinanceTracker.Infrastructure.Reports;
using Microsoft.EntityFrameworkCore;
using ContractAssetLinkKind = FinanceTracker.Contracts.Assets.AssetLinkKind;
using DomainAsset = FinanceTracker.Domain.Assets.Asset;
using DomainAssetLinkKind = FinanceTracker.Domain.Assets.AssetLinkKind;

namespace FinanceTracker.Infrastructure.Assets;

/// <summary>
/// What an asset costs to own. The transactions marked as its costs, and the payments of bills that are a cost of it
/// unless a payment is linked to an asset itself. Everyone's count, whoever's account they're on.
/// </summary>
internal static class AssetCosts
{
    /// <summary>
    /// What a payment with no tag and no bank category counts under.
    /// </summary>
    public const string Untagged = "Untagged";

    /// <summary>
    /// How many full months the running costs look back.
    /// </summary>
    private const int Months = 12;

    /// <summary>
    /// The costs of each of <paramref name="assetIds"/>, untracked. Each was paid once, so a joint account's hidden
    /// copy is left out unless it fills a gap.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="assetIds">The assets.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<List<AssetCostPayment>> LoadAsync(FinanceTrackerContext context,
        IReadOnlyCollection<Guid> assetIds, CancellationToken cancellationToken)
    {
        if (assetIds.Count == 0)
        {
            return [];
        }

        IQueryable<Guid> hiddenCopies = context.JointAccounts.Select(static x => x.HiddenAccountId);

        // The kind is encrypted, so the costs are picked out once read
        List<BankTransaction> linked = await context.BankTransactions.AsNoTracking()
            .Where(x => x.AssetPayment != null && x.AssetPayment.AssetId != null &&
                        assetIds.Contains(x.AssetPayment.AssetId.Value))
            .Where(x => x.FillsJointGap || !hiddenCopies.Contains(x.AccountId))
            .ToListAsync(cancellationToken);

        List<AssetCostPayment> costs = linked
            .Where(static x => x.AssetPayment!.Kind == DomainAssetLinkKind.Cost)
            .Select(static x => new AssetCostPayment(x.AssetPayment!.AssetId!.Value, x, BillName: null))
            .ToList();

        List<Bill> bills = await context.Bills.AsNoTracking()
            .Where(x => x.AssetId != null && assetIds.Contains(x.AssetId.Value))
            .ToListAsync(cancellationToken);

        if (bills.Count == 0)
        {
            return costs;
        }

        Dictionary<Guid, Bill> billsById = bills.ToDictionary(static x => x.Id);
        List<Guid> billIds = [.. billsById.Keys];

        // A payment linked to an asset itself, or said to be for none, follows its own link
        List<BankTransaction> billPayments = await context.BankTransactions.AsNoTracking()
            .Where(x => x.BillPayment != null && x.BillPayment.BillId != null &&
                        billIds.Contains(x.BillPayment.BillId.Value))
            .Where(x => x.AssetPayment == null)
            .Where(x => x.FillsJointGap || !hiddenCopies.Contains(x.AccountId))
            .ToListAsync(cancellationToken);

        foreach (BankTransaction payment in billPayments)
        {
            Bill bill = billsById[payment.BillPayment!.BillId!.Value];
            costs.Add(new AssetCostPayment(bill.AssetId!.Value, payment, bill.Name));
        }

        return costs;
    }

    /// <summary>
    /// The names of the user's and others' tags on <paramref name="costs"/>, by id. Names are encrypted, so they're
    /// read and decrypted.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="costs">The costs.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<Dictionary<Guid, string>> TagNamesAsync(FinanceTrackerContext context,
        IReadOnlyCollection<AssetCostPayment> costs, CancellationToken cancellationToken)
    {
        List<Guid> ids = costs
            .SelectMany(static x => CustomTagIds(x.Transaction))
            .Distinct()
            .ToList();

        if (ids.Count == 0)
        {
            return [];
        }

        return await context.CustomClassifications.AsNoTracking()
            .Where(x => ids.Contains(x.Id))
            .ToDictionaryAsync(static x => x.Id, static x => x.Tag, cancellationToken);
    }

    /// <summary>
    /// What <paramref name="valued"/> costs to own. The last 12 full months by month and tag, the total since the
    /// user got it, and how its value changed over the same months.
    /// </summary>
    /// <param name="valued">The asset and what changed its value.</param>
    /// <param name="costs">Its costs, everyone's.</param>
    /// <param name="tagNames">Tag names by id.</param>
    /// <param name="seen">Its costs on accounts the user sees, latest first.</param>
    /// <param name="today">Today where the user is.</param>
    /// <param name="timeZone">Where the user is, for the day each was paid.</param>
    public static AssetRunningCosts Build(ValuedAsset valued, IReadOnlyCollection<AssetCostPayment> costs,
        IReadOnlyDictionary<Guid, string> tagNames, List<AssetCostItem> seen, DateOnly today, TimeZoneInfo timeZone)
    {
        DateOnly thisMonth = new(today.Year, today.Month, 1);
        DateOnly from = thisMonth.AddMonths(-Months);
        DateOnly to = thisMonth.AddDays(-1);
        List<BankTransaction> transactions = costs.Select(static x => x.Transaction).ToList();

        List<AssetCostMonth> months = [];

        for (int month = 0; month < Months; month++)
        {
            DateOnly first = from.AddMonths(month);
            DateOnly last = first.AddMonths(1).AddDays(-1);
            List<BankTransaction> inMonth = Between(transactions, first, last, timeZone);
            months.Add(Month(first, inMonth, tagNames));
        }

        decimal total = months.Sum(static x => x.Total);
        DateOnly since = Since(valued.Asset, timeZone);

        return new AssetRunningCosts
        {
            From = from,
            To = to,
            Total = total,
            MonthlyAverage = Math.Round(total / Months, 2, MidpointRounding.AwayFromZero),
            Months = months,
            Since = since,
            SinceTotal = Between(transactions, since, today, timeZone).Sum(Cost),
            ValueChange = ValueChange(valued, from, to),
            Payments = seen
        };
    }

    /// <summary>
    /// What <paramref name="costs"/> came to from <paramref name="first"/> to <paramref name="last"/>, money back
    /// taking off.
    /// </summary>
    /// <param name="costs">The costs.</param>
    /// <param name="first">The first day.</param>
    /// <param name="last">The last day.</param>
    /// <param name="timeZone">Where the user is.</param>
    public static decimal TotalBetween(IEnumerable<AssetCostPayment> costs, DateOnly first, DateOnly last,
        TimeZoneInfo timeZone) =>
        Between(costs.Select(static x => x.Transaction), first, last, timeZone).Sum(Cost);

    /// <summary>
    /// A cost as the API sends it.
    /// </summary>
    /// <param name="cost">The cost.</param>
    /// <param name="accountName">Its account's name.</param>
    /// <param name="ruleName">The rule that marked it, null when none did or it pays a bill.</param>
    public static AssetCostItem ToItem(AssetCostPayment cost, string accountName, string? ruleName)
    {
        BankTransaction transaction = cost.Transaction;
        DecisionSource source = transaction.AssetPayment?.Source ?? transaction.BillPayment!.Source;

        return new AssetCostItem
        {
            TransactionId = transaction.Id,
            Description = transaction.Description,
            AccountName = accountName,
            Amount = Cost(transaction),
            PaidAt = transaction.OccurredAt,
            DecidedBy = DebtMapper.DecidedBy(source),
            RuleName = ruleName,
            BillName = cost.BillName
        };
    }

    /// <summary>
    /// The API's link kind as the domain has it.
    /// </summary>
    /// <param name="kind">The kind.</param>
    public static DomainAssetLinkKind ToDomain(ContractAssetLinkKind kind) => (DomainAssetLinkKind)(int)kind;

    /// <summary>
    /// The domain's link kind as the API has it.
    /// </summary>
    /// <param name="kind">The kind.</param>
    public static ContractAssetLinkKind ToContract(DomainAssetLinkKind kind) => (ContractAssetLinkKind)(int)kind;

    /// <summary>
    /// What a month cost, each payment once, and by tag.
    /// </summary>
    /// <param name="month">The month's first day.</param>
    /// <param name="transactions">Its costs.</param>
    /// <param name="tagNames">Tag names by id.</param>
    private static AssetCostMonth Month(DateOnly month, List<BankTransaction> transactions,
        IReadOnlyDictionary<Guid, string> tagNames)
    {
        Dictionary<string, decimal> byTag = new(StringComparer.CurrentCultureIgnoreCase);

        foreach (BankTransaction transaction in transactions)
        {
            foreach (string tag in TagsOf(transaction, tagNames))
            {
                byTag[tag] = byTag.GetValueOrDefault(tag) + CostUnder(transaction, tag, tagNames);
            }
        }

        return new AssetCostMonth
        {
            Month = month,
            Total = transactions.Sum(Cost),
            Tags = byTag
                .Where(static x => x.Value != 0)
                .OrderByDescending(static x => x.Value)
                .ThenBy(static x => x.Key, StringComparer.CurrentCultureIgnoreCase)
                .Select(static x => new AssetCostTag { Tag = x.Key, Amount = x.Value })
                .ToList()
        };
    }

    /// <summary>
    /// The tags a payment counts under. The user's tags, or the bank's categories without any, or
    /// <see cref="Untagged"/>.
    /// </summary>
    /// <param name="transaction">The payment.</param>
    /// <param name="tagNames">Tag names by id.</param>
    private static List<string> TagsOf(BankTransaction transaction, IReadOnlyDictionary<Guid, string> tagNames)
    {
        List<string> custom = CustomTagIds(transaction)
            .Select(id => tagNames.GetValueOrDefault(id))
            .OfType<string>()
            .Distinct()
            .ToList();

        if (custom.Count > 0)
        {
            return custom;
        }

        List<string> bank = transaction.VisibleProviderClassifications.Distinct().ToList();

        if (bank.Count > 0)
        {
            return bank;
        }

        return [Untagged];
    }

    /// <summary>
    /// What a payment costs under one of its tags. Only the parts of a split with the user's tag, otherwise all of it.
    /// </summary>
    /// <param name="transaction">The payment.</param>
    /// <param name="tag">The tag.</param>
    /// <param name="tagNames">Tag names by id.</param>
    private static decimal CostUnder(BankTransaction transaction, string tag,
        IReadOnlyDictionary<Guid, string> tagNames) =>
        -ReportService.Matching(transaction, [tag], tagNames).Amount;

    /// <summary>
    /// The user's tags on a payment, on the whole of it or on its parts.
    /// </summary>
    /// <param name="transaction">The payment.</param>
    private static IEnumerable<Guid> CustomTagIds(BankTransaction transaction) =>
        transaction.CustomClassificationIds.Concat(transaction.Splits.Select(static x => x.TagId).OfType<Guid>());

    /// <summary>
    /// What a payment cost, money out positive and money back taking off.
    /// </summary>
    /// <param name="transaction">The payment.</param>
    private static decimal Cost(BankTransaction transaction) => -transaction.Amount;

    /// <summary>
    /// The payments made from <paramref name="first"/> to <paramref name="last"/>, where the user is.
    /// </summary>
    /// <param name="transactions">The payments.</param>
    /// <param name="first">The first day.</param>
    /// <param name="last">The last day.</param>
    /// <param name="timeZone">Where the user is.</param>
    private static List<BankTransaction> Between(IEnumerable<BankTransaction> transactions, DateOnly first,
        DateOnly last, TimeZoneInfo timeZone) =>
        transactions
            .Where(x => x.OccurredAt.LocalDayIn(timeZone) >= first && x.OccurredAt.LocalDayIn(timeZone) <= last)
            .ToList();

    /// <summary>
    /// The day its costs count from, when the user got it or else when it was added.
    /// </summary>
    /// <param name="asset">The asset.</param>
    /// <param name="timeZone">Where the user is.</param>
    private static DateOnly Since(DomainAsset asset, TimeZoneInfo timeZone) =>
        asset.OwnedSince ?? asset.Created.LocalDayIn(timeZone);

    /// <summary>
    /// How much its value rose from the day before <paramref name="from"/> to <paramref name="to"/>, null without a
    /// value at the start.
    /// </summary>
    /// <param name="valued">The asset and what changed its value.</param>
    /// <param name="from">The first day.</param>
    /// <param name="to">The last day.</param>
    private static decimal? ValueChange(ValuedAsset valued, DateOnly from, DateOnly to)
    {
        if (valued.ValueOn(from.AddDays(-1)) is not { } start || valued.ValueOn(to) is not { } end)
        {
            return null;
        }

        return end - start;
    }
}
