using System.Globalization;
using FinanceTracker.Contracts.Money;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.TaxYears;
using FinanceTracker.Domain.Assets;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.PaydayAllocations;
using FinanceTracker.Domain.TaxYears;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Assets;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Common.Persistence;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Infrastructure.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.TaxYears;

/// <inheritdoc cref="ITaxYearService"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<ITaxYearService>]
public class TaxYearService : ServiceBase<TaxYearService>, ITaxYearService
{
    private readonly TimeProvider _timeProvider;
    private readonly IAccountScope _accountScope;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="accountScope">Which accounts the user can see.</param>
    public TaxYearService(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<TaxYearService> logger,
        TimeProvider timeProvider, IAccountScope accountScope) : base(currentUser, financeTrackerContextFactory,
        logger)
    {
        _timeProvider = timeProvider;
        _accountScope = accountScope;
    }

    /// <inheritdoc/>
    public async Task<TaxYearSummary> GetTaxYearAsync(int? startYear, CancellationToken cancellationToken)
    {
        TaxYear year = Year(startYear);

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        return await SummaryAsync(context, year, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<TaxYearSummary> ChangeAllowancesAsync(ChangeTaxYearAllowances change, int? startYear,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(change);
        TaxYear year = Year(startYear);

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        TaxYearSettings settings = await TaxYearSettingsFor.UserAsync(context, UserId, cancellationToken);
        settings.ChangeAllowances(change.IsaAllowance, change.SavingsAllowance);
        await context.SaveChangesAsync(cancellationToken);
        Logger.LogChanged(UserId, "changed", "tax year allowances", settings.Id);

        return await SummaryAsync(context, year, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<TaxYearSummary> ChangeIsaPaidElsewhereAsync(Guid assetId, ChangeIsaPaidElsewhere change,
        int? startYear, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(change);
        TaxYear year = Year(startYear);

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // Only their own, as an ISA's allowance is its owner's
        Asset asset = await context.Assets.OwnedBy(UserId)
            .SingleOrNotFoundAsync(x => x.Id == assetId, "asset", cancellationToken);

        asset.SetIsaPaidElsewhere(year.StartYear, change.Amount);

        await context.SaveChangesAsync(cancellationToken);

        Logger.LogChanged(UserId, "changed", "ISA paid in elsewhere on", assetId);

        return await SummaryAsync(context, year, cancellationToken);
    }

    /// <summary>
    /// The tax year starting in <paramref name="startYear"/>, or the one today is in.
    /// </summary>
    /// <param name="startYear">The year it starts in, null for the current one.</param>
    /// <exception cref="ArgumentOutOfRangeException">It starts after the current tax year, or before any could.
    /// </exception>
    private TaxYear Year(int? startYear)
    {
        TaxYear current = TaxYear.Containing(_timeProvider.Today);
        if (startYear is not { } start)
        {
            return current;
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(start, 1, nameof(startYear));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(start, current.StartYear, nameof(startYear));
        return new TaxYear(start);
    }

    /// <summary>
    /// <paramref name="year"/>'s ISA payments and savings interest against the user's allowances. Their own
    /// accounts count, and their joint ones as the shown copy has them.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="year">The tax year.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<TaxYearSummary> SummaryAsync(FinanceTrackerContext context, TaxYear year,
        CancellationToken cancellationToken)
    {
        TaxYearSettings settings = await context.TaxYearSettings.OwnedBy(UserId).AsNoTracking()
                                       .SingleOrDefaultAsync(cancellationToken) ??
                                   new TaxYearSettings(UserId);

        AccountsInView view = await _accountScope.ResolveAllAsync(context, cancellationToken);
        List<Guid> ownIds = [.. view.OwnAccountIds];
        List<Guid> hiddenIds = [.. view.HiddenAccountIds];

        // A joint account counts once, as its shown copy, whichever person's copy that is
        HashSet<Guid> jointIds = [.. await context.JointAccounts
            .Where(x => ownIds.Contains(x.ShownAccountId) || hiddenIds.Contains(x.HiddenAccountId))
            .Select(static x => x.ShownAccountId)
            .ToListAsync(cancellationToken)];
        List<Guid> countedIds = [.. ownIds.Union(jointIds)];

        List<BankAccount> accounts = await context.BankAccounts.AsNoTracking()
            .Where(x => countedIds.Contains(x.Id))
            .ToListAsync(cancellationToken);
        Dictionary<Guid, string> names = accounts.ToDictionary(static x => x.Id, static x => x.DisplayName);
        HashSet<Guid> isaIds = [.. accounts.Where(x => x.IsIsa && view.OwnAccountIds.Contains(x.Id))
            .Select(static x => x.Id)];

        List<BankTransaction> transactions = await TransactionsAsync(context, year, countedIds, hiddenIds,
            cancellationToken);
        TimeZoneInfo timeZone = _timeProvider.LocalTimeZone;
        Dictionary<Guid, decimal> paidIn =
            TaxYearAllowances.IsaPaidIn(transactions, isaIds, x => view.ShownAs(x.AccountId), year, timeZone);
        Dictionary<Guid, decimal> interest = TaxYearAllowances.InterestEarned(transactions, isaIds, jointIds,
            x => view.ShownAs(x.AccountId), year, timeZone);
        List<TaxYearIsaAsset> isaAssets = await IsaAssetsAsync(context, year, cancellationToken);

        return new TaxYearSummary
        {
            StartYear = year.StartYear,
            Start = year.Start,
            End = year.End,
            IsCurrent = year.Contains(_timeProvider.Today),
            IsaAllowance = settings.IsaAllowance,
            IsaPaidIn = paidIn.Values.Sum() + isaAssets.Sum(static x => x.Amount),
            IsaAccounts = [.. isaIds.Select(x => Account(x, names, paidIn.GetValueOrDefault(x), jointIds))
                .OrderBy(static x => x.Name, StringComparer.CurrentCultureIgnoreCase)],
            IsaAssets = isaAssets,
            SavingsAllowance = settings.SavingsAllowance,
            InterestEarned = interest.Values.Sum(),
            InterestAccounts = [.. interest.Select(x => Account(x.Key, names, x.Value, jointIds))
                .OrderByDescending(static x => x.Amount)
                .ThenBy(static x => x.Name, StringComparer.CurrentCultureIgnoreCase)]
        };
    }

    /// <summary>
    /// The user's own assets that are ISAs, with what was paid into each in <paramref name="year"/>. Through
    /// transactions linked to it on anyone's account, as paying into someone's ISA uses their allowance, payday lines
    /// into it, and what they say they paid in from elsewhere.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="year">The tax year.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<TaxYearIsaAsset>> IsaAssetsAsync(FinanceTrackerContext context, TaxYear year,
        CancellationToken cancellationToken)
    {
        // Whether it's an ISA is encrypted, so it's picked out once read
        List<Asset> owned = await context.Assets.OwnedBy(UserId).AsNoTracking().ToListAsync(cancellationToken);
        List<Asset> isas = [.. owned.Where(static x => x.IsIsa)];
        if (isas.Count == 0)
        {
            return [];
        }

        List<Guid> ids = [.. isas.Select(static x => x.Id)];
        List<BankTransaction> linked = await SharedAssets.PaymentsAsync(context, ids, cancellationToken);
        HashSet<Guid> linkedIds = [.. linked.Select(static x => x.Id)];
        HashSet<Guid> isaAccountIds = await IsaAccountsAsync(context, linked, cancellationToken);
        List<PaydayAllocationMonth> paydays = await SharedAssets.PaydaysAsync(context, isas, cancellationToken);
        TimeZoneInfo timeZone = _timeProvider.LocalTimeZone;

        List<TaxYearIsaAsset> assets = [];
        foreach (Asset asset in isas.OrderBy(static x => x.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            IEnumerable<BankTransaction> its = linked.Where(x => x.AssetPayment!.AssetId == asset.Id);
            IEnumerable<AllocationMonthLine> lines = paydays.SelectMany(x => x.LinesInto(asset.Id, linkedIds));
            decimal elsewhere = asset.IsaPaidElsewhereIn(year.StartYear);
            assets.Add(new TaxYearIsaAsset
            {
                AssetId = asset.Id,
                Name = asset.Name,
                Amount = TaxYearAllowances.IsaAssetPaidIn(its, isaAccountIds, lines, elsewhere, year, timeZone),
                PaidElsewhere = elsewhere
            });
        }

        return assets;
    }

    /// <summary>
    /// Which of the accounts <paramref name="transactions"/> are on are ISAs, whose money moving into an ISA asset is
    /// a transfer between ISAs.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="transactions">The transactions.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<HashSet<Guid>> IsaAccountsAsync(FinanceTrackerContext context,
        List<BankTransaction> transactions, CancellationToken cancellationToken)
    {
        List<Guid> accountIds = [.. transactions.Select(static x => x.AccountId).Distinct()];

        List<BankAccount> accounts = await context.BankAccounts.AsNoTracking()
            .Where(x => accountIds.Contains(x.Id))
            .ToListAsync(cancellationToken);

        return [.. accounts.Where(static x => x.IsIsa).Select(static x => x.Id)];
    }

    /// <summary>
    /// The transactions on <paramref name="accountIds"/> around <paramref name="year"/>, and those on the user's
    /// hidden copies of joint accounts that fill a gap. Dates are encrypted, so the day index narrows them to a day
    /// either side and <see cref="TaxYearAllowances"/> to the exact days where the user is. Only those in the app's
    /// currency, as allowances are in it.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="year">The tax year.</param>
    /// <param name="accountIds">The accounts that count.</param>
    /// <param name="hiddenIds">The user's hidden copies of joint accounts.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<List<BankTransaction>> TransactionsAsync(FinanceTrackerContext context, TaxYear year,
        List<Guid> accountIds, List<Guid> hiddenIds, CancellationToken cancellationToken)
    {
        DateTime from = year.Start.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddDays(-1);
        DateTime to = year.End.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddDays(2);

        List<BankTransaction> transactions = await context.BankTransactions.AsNoTracking()
            .Where(x => accountIds.Contains(x.AccountId) || (x.FillsJointGap && hiddenIds.Contains(x.AccountId)))
            .WhereEncryptedDayWithin(x => x.OccurredAt, from, to, context)
            .ToListAsync(cancellationToken);

        return [.. transactions.Where(static x => AppCurrency.IsApps(x.Currency, CultureInfo.CurrentCulture))];
    }

    /// <summary>
    /// One account's part of the summary.
    /// </summary>
    /// <param name="accountId">The account.</param>
    /// <param name="names">Each account's name.</param>
    /// <param name="amount">Its amount.</param>
    /// <param name="jointIds">The joint accounts.</param>
    private static TaxYearAccount Account(Guid accountId, Dictionary<Guid, string> names, decimal amount,
        HashSet<Guid> jointIds) => new()
    {
        AccountId = accountId,
        Name = names.GetValueOrDefault(accountId, string.Empty),
        Amount = amount,
        IsJoint = jointIds.Contains(accountId)
    };
}
