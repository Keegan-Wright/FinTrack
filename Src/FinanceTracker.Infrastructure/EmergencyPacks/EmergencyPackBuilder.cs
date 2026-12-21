using FinanceTracker.Domain.Assets;
using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.Debts;
using FinanceTracker.Domain.EmergencyPacks;
using FinanceTracker.Domain.Identity;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Connections;
using FinanceTracker.Domain.Renewals;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Assets;
using FinanceTracker.Infrastructure.Bills;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Debts;
using FinanceTracker.Infrastructure.Exports.Pdf;
using FinanceTracker.Infrastructure.Renewals;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.EmergencyPacks;

/// <summary>
/// Gathers the pack from the user's accounts, assets, renewals, debts and bills, their own and those joint or shared
/// with them. It names where each is and how to find it, never a password or a full account number, and no balances
/// or values, as they'd soon be out of date.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IEmergencyPackBuilder>]
public sealed class EmergencyPackBuilder : ServiceBase<EmergencyPackBuilder>, IEmergencyPackBuilder
{
    /// <summary>
    /// How many of an account number's last digits are shown.
    /// </summary>
    private const int LastDigits = 4;

    private readonly IAccountScope _accountScope;

    /// <param name="currentUser">The signed in user.</param>
    /// <param name="financeTrackerContextFactory">Makes the context it reads through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="accountScope">Works out the accounts the user sees, their own, joint and shared.</param>
    public EmergencyPackBuilder(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<EmergencyPackBuilder> logger,
        IAccountScope accountScope)
        : base(currentUser, financeTrackerContextFactory, logger) =>
        _accountScope = accountScope;

    /// <inheritdoc/>
    public async Task<EmergencyPackContent> BuildAsync(DateOnly today, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        FinanceTrackerUser owner = await context.Users.AsNoTracking()
            .SingleAsync(x => x.Id == UserId, cancellationToken);

        EmergencyPack? pack = await context.EmergencyPacks.AsNoTracking().OwnedBy(UserId)
            .SingleOrDefaultAsync(cancellationToken);

        AccountsInView view = await _accountScope.ResolveAllAsync(context, cancellationToken);

        return new EmergencyPackContent(PersonNames.Full(owner), today, pack?.Contacts ?? [], pack?.Notes,
            await AccountsAsync(context, view, cancellationToken),
            await AssetsAsync(context, cancellationToken),
            await RenewalsAsync(context, cancellationToken),
            await DebtsAsync(context, view, cancellationToken),
            await BillsAsync(context, view, cancellationToken));
    }

    /// <summary>
    /// The accounts the user sees, each with its bank and the last digits of its number, a joint one once.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="view">The accounts the user sees.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<List<PackRow>> AccountsAsync(FinanceTrackerContext context, AccountsInView view,
        CancellationToken cancellationToken)
    {
        List<Guid> accountIds = view.OwnAccountIds.Union(view.SharedAccountIds)
            .Where(x => !view.HiddenAccountIds.Contains(x))
            .ToList();

        HashSet<Guid> jointIds = [.. await context.JointAccounts.AsNoTracking()
            .Where(x => accountIds.Contains(x.ShownAccountId))
            .Select(static x => x.ShownAccountId)
            .ToListAsync(cancellationToken)];

        List<BankAccount> accounts = await context.BankAccounts.AsNoTracking()
            .Where(x => accountIds.Contains(x.Id))
            .ToListAsync(cancellationToken);

        List<Guid> connectionIds = accounts.Select(static x => x.ConnectionId).Distinct().ToList();

        Dictionary<Guid, string> banks = await context.BankConnections.AsNoTracking()
            .Where(x => connectionIds.Contains(x.Id))
            .ToDictionaryAsync(static x => x.Id, static x => x.Name, cancellationToken);

        Dictionary<Guid, string> owners = await OwnerNamesAsync(context, view.SharedOwnerIds, cancellationToken);
        List<PackRow> rows = [];

        foreach (BankAccount account in accounts)
        {
            string? whose = AccountWhose(account.Id, view, jointIds, owners);

            rows.Add(new PackRow(account.DisplayName, banks.GetValueOrDefault(account.ConnectionId),
                EndingIn(account.Identifier), whose));
        }

        return SortedByName(rows);
    }

    /// <summary>
    /// Joint, whose it is when it's shared with the user, or null for their own.
    /// </summary>
    /// <param name="accountId">The account.</param>
    /// <param name="view">The accounts the user sees.</param>
    /// <param name="jointIds">The joint accounts.</param>
    /// <param name="owners">Each owner's name.</param>
    private static string? AccountWhose(Guid accountId, AccountsInView view, HashSet<Guid> jointIds,
        Dictionary<Guid, string> owners)
    {
        if (jointIds.Contains(accountId))
        {
            return "Joint";
        }

        if (view.SharedOwners.TryGetValue(accountId, out Guid ownerId))
        {
            return SharedBy(owners.GetValueOrDefault(ownerId));
        }

        return null;
    }

    /// <summary>
    /// e.g. <c>Ending 1234</c>, from the account number or else the IBAN, null when neither is known.
    /// </summary>
    /// <param name="identifier">The account's number.</param>
    private static string? EndingIn(AccountIdentifier identifier)
    {
        string? number = identifier.Number ?? identifier.Iban;

        if (string.IsNullOrWhiteSpace(number) || number.Length < LastDigits)
        {
            return null;
        }

        return $"Ending {number[^LastDigits..]}";
    }

    /// <summary>
    /// The user's assets and those shared with them, each with what it is.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<PackRow>> AssetsAsync(FinanceTrackerContext context, CancellationToken cancellationToken)
    {
        List<VisibleItem<Asset>> assets = await SharedAssets.ForAsync(context, UserId, justMe: false,
            cancellationToken);

        return SortedByName(assets.Select(static x => new PackRow(x.Item.Name, PackText.AssetKind(x.Item.Kind),
            x.Item.IsIsa ? "ISA" : null, SharedBy(x.SharedBy))));
    }

    /// <summary>
    /// The user's renewals and those shared with them, with who each is with, its reference and when it's due.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<PackRow>> RenewalsAsync(FinanceTrackerContext context,
        CancellationToken cancellationToken)
    {
        List<VisibleItem<Renewal>> renewals = await SharedRenewals.ForAsync(context, UserId, justMe: false,
            cancellationToken);

        return renewals
            .OrderBy(static x => x.Item.RenewsOn)
            .Select(static x => new PackRow(x.Item.Name,
                PackText.Joined(PackText.RenewalKind(x.Item.Kind), x.Item.Provider),
                PackText.Joined(x.Item.Reference, $"Due {PdfFormat.LongDate(x.Item.RenewsOn)}", x.Item.Notes),
                SharedBy(x.SharedBy)))
            .ToList();
    }

    /// <summary>
    /// The user's debts and those shared with them, with who each is owed to.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="view">The accounts the user sees.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<PackRow>> DebtsAsync(FinanceTrackerContext context, AccountsInView view,
        CancellationToken cancellationToken)
    {
        List<VisibleItem<Debt>> debts = await SharedDebts.ForAsync(context, UserId, view, cancellationToken);

        return SortedByName(debts.Select(static x => new PackRow(x.Item.Name, x.Item.Lender, null,
            SharedBy(x.SharedBy))));
    }

    /// <summary>
    /// The user's bills and those shared with them, with who's paid and how much how often, to spot each on a
    /// statement.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="view">The accounts the user sees.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<PackRow>> BillsAsync(FinanceTrackerContext context, AccountsInView view,
        CancellationToken cancellationToken)
    {
        List<VisibleItem<Bill>> bills = await SharedBills.ForAsync(context, UserId, view, cancellationToken);

        return SortedByName(bills.Select(static x => new PackRow(x.Item.Name, x.Item.Payee,
            $"{PdfFormat.Money(x.Item.ExpectedAmount)} {PackText.Frequency(x.Item.Frequency)}",
            SharedBy(x.SharedBy))));
    }

    /// <summary>
    /// Each of <paramref name="userIds"/>' first and last name.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="userIds">The people.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<Dictionary<Guid, string>> OwnerNamesAsync(FinanceTrackerContext context,
        IReadOnlyList<Guid> userIds, CancellationToken cancellationToken)
    {
        List<FinanceTrackerUser> users = await context.Users.AsNoTracking()
            .Where(x => userIds.Contains(x.Id))
            .ToListAsync(cancellationToken);

        return users.ToDictionary(static x => x.Id, PersonNames.Full);
    }

    /// <summary>
    /// e.g. <c>Jane Doe's</c>, null when it's the user's own.
    /// </summary>
    /// <param name="sharedBy">Its owner's name, null when it's the user's own.</param>
    private static string? SharedBy(string? sharedBy)
    {
        if (sharedBy is null)
        {
            return null;
        }

        return $"{sharedBy}'s";
    }

    /// <summary>
    /// The rows in name order.
    /// </summary>
    /// <param name="rows">The rows.</param>
    private static List<PackRow> SortedByName(IEnumerable<PackRow> rows) =>
        rows.OrderBy(static x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
}
