using System.Runtime.CompilerServices;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Household;
using FinanceTracker.Contracts.HouseholdMember;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.Identity;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.OpenBanking.Transfers;
using FinanceTracker.Domain.PayPeriods;
using FinanceTracker.Domain.Rules;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.OpenBanking.Transfers;
using FinanceTracker.Infrastructure.Sharing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using HouseholdMember = FinanceTracker.Contracts.HouseholdMember.HouseholdMember;

namespace FinanceTracker.Infrastructure.HouseholdMembers;

/// <inheritdoc cref="IHouseholdMemberService"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IHouseholdMemberService>]
public class HouseholdMemberService : ServiceBase<HouseholdMemberService>, IHouseholdMemberService
{
    private readonly ITransferMatchingService _transferMatchingService;
    private readonly IAccountScope _accountScope;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="transferMatchingService">Matches transfers.</param>
    /// <param name="accountScope">Which accounts the user can see, for whose pay counts towards the household's
    /// income.</param>
    public HouseholdMemberService(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<HouseholdMemberService> logger,
        ITransferMatchingService transferMatchingService, IAccountScope accountScope)
        : base(currentUser, financeTrackerContextFactory, logger)
    {
        _transferMatchingService = transferMatchingService;
        _accountScope = accountScope;
    }

    /// <inheritdoc/>
    public async Task<HouseholdIncome> GetHouseholdIncomeAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // Just me is the user's own income. Otherwise every account they can see counts, as a linked person's pay
        // is household income whether or not its account shows in their view
        AccountsInView view = await _accountScope.ResolveAsync(context, cancellationToken);
        List<HouseholdEarner> earners;

        if (view.IsJustMe)
        {
            earners = [(await EarnersAsync(context, view, cancellationToken))[0]];
        }
        else
        {
            AccountsInView everything = await _accountScope.ResolveAllAsync(context, cancellationToken);
            earners = await EarnersAsync(context, everything, cancellationToken);
        }

        List<PersonIncome> people = earners.Select(static x => new PersonIncome
        {
            HouseholdMemberId = x.HouseholdMemberId,
            IsYou = x.IsYou,
            Name = x.Name,
            Source = x.Source,
            Monthly = x.Monthly
        }).ToList();

        return new HouseholdIncome
        {
            People = people,
            Monthly = people.Sum(static x => x.Monthly),
            IsKnown = people.Any(static x => x.Source != IncomeSource.None),
            IsJustYou = view.IsJustMe
        };
    }

    /// <summary>
    /// The user and their household members, each with what's known of their income. The user's pay while their
    /// income follows it, each linked person's pay when the account it's paid into is in
    /// <paramref name="everything"/>, otherwise the monthly income on the Household page.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="everything">Every account the user can see.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>The user first, then their members by name.</returns>
    private async Task<List<HouseholdEarner>> EarnersAsync(FinanceTrackerContext context, AccountsInView everything,
        CancellationToken cancellationToken)
    {
        List<Domain.Household.HouseholdMember> members = await context.HouseholdMembers.OwnedBy(UserId)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        List<Guid> payees =
        [
            UserId,
            .. members.Where(static x => x.LinkedUserId is not null).Select(static x => x.LinkedUserId!.Value)
        ];

        List<PaySchedule> schedules = await context.PaySchedules.OwnedByAny(payees).AsNoTracking()
            .ToListAsync(cancellationToken);

        List<HouseholdEarner> earners =
            [You(members.SingleOrDefault(static x => x.IsSelf), PayOf(schedules, UserId, everything))];

        foreach (Domain.Household.HouseholdMember member in members.Where(static x => !x.IsSelf)
                     .OrderBy(static x => x.FirstName).ThenBy(static x => x.LastName))
        {
            PaySchedule? pay = null;

            if (member.LinkedUserId is { } linkedUserId)
            {
                pay = PayOf(schedules, linkedUserId, everything);
            }

            earners.Add(new HouseholdEarner(member.Id, false, FullName(member.FirstName, member.LastName), pay,
                member.MonthlyIncome));
        }

        return earners;
    }

    /// <summary>
    /// The user, from their own member. Their income follows their pay unless they gave one themselves, and a user
    /// not yet in their own household has it follow their pay.
    /// </summary>
    /// <param name="self">Their own member, null before they're added to their household.</param>
    /// <param name="ownPay">Their pay, null until it's found.</param>
    private static HouseholdEarner You(Domain.Household.HouseholdMember? self, PaySchedule? ownPay)
    {
        if (self is null)
        {
            return new HouseholdEarner(null, true, null, ownPay, null);
        }

        PaySchedule? followed = self.IncomeFollowsPay ? ownPay : null;

        return new HouseholdEarner(self.Id, true, FullName(self.FirstName, self.LastName), followed,
            self.MonthlyIncome);
    }

    /// <summary>
    /// The pay of <paramref name="payee"/>, when it's paid into an account in <paramref name="everything"/>.
    /// </summary>
    private static PaySchedule? PayOf(List<PaySchedule> schedules, Guid payee, AccountsInView everything) =>
        schedules.SingleOrDefault(x => x.UserId == payee && everything.Contains(x.AccountId));

    /// <inheritdoc/>
    public async IAsyncEnumerable<HouseholdMember> GetHouseholdMembersAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        List<Domain.Household.HouseholdMember> members = await context.HouseholdMembers.OwnedBy(UserId)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        Dictionary<Guid, string> usernames = await UsernamesAsync(context, members, cancellationToken);

        foreach (Domain.Household.HouseholdMember householdMember in members.OrderByDescending(static x => x.IsSelf))
        {
            yield return ToContract(householdMember, usernames);
        }
    }

    /// <inheritdoc/>
    public async Task<HouseholdMember> AddHouseholdMemberAsync(AddHouseholdMember categoryToAdd,
        CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        await EnsureNameIsFreeAsync(context, categoryToAdd.FirstName, categoryToAdd.LastName, null,
            cancellationToken);

        Domain.Household.HouseholdMember householdMember = new(UserId, categoryToAdd.FirstName,
            categoryToAdd.LastName, categoryToAdd.MonthlyIncome);

        context.HouseholdMembers.Add(householdMember);

        await NameCheck.SaveKeepingNamesApartAsync(context, NameTakenException.Person,
            FullName(categoryToAdd.FirstName, categoryToAdd.LastName), cancellationToken);

        Logger.LogChanged(UserId, "created", "household member", householdMember.Id);

        return ToContract(householdMember, await UsernamesAsync(context, [householdMember], cancellationToken));
    }

    /// <inheritdoc/>
    public async Task<HouseholdMember> UpdateHouseholdMemberAsync(Guid id, UpdateHouseholdMember request,
        CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        Domain.Household.HouseholdMember householdMember =
            await context.HouseholdMembers.OwnedBy(UserId)
                .SingleOrNotFoundAsync(x => x.Id == id, "household member", cancellationToken);

        RefuseForSelf(householdMember, "Your name comes from your profile, change your income on its own.");
        await EnsureNameIsFreeAsync(context, request.FirstName, request.LastName, id, cancellationToken);
        householdMember.Rename(request.FirstName, request.LastName);
        householdMember.ChangeMonthlyIncome(request.MonthlyIncome);

        await NameCheck.SaveKeepingNamesApartAsync(context, NameTakenException.Person,
            FullName(request.FirstName, request.LastName), cancellationToken);

        Logger.LogChanged(UserId, "updated", "household member", id);

        return ToContract(householdMember, await UsernamesAsync(context, [householdMember], cancellationToken));
    }

    /// <inheritdoc/>
    public async Task<HouseholdMember> UpdateOwnIncomeAsync(UpdateOwnIncome request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        Domain.Household.HouseholdMember self = await context.HouseholdMembers.OwnedBy(UserId)
            .SingleOrNotFoundAsync(static x => x.IsSelf, "household member", cancellationToken);

        self.ChooseOwnIncome(request.MonthlyIncome, request.FollowsPay);

        if (request.FollowsPay)
        {
            // Filled in straight away when their pay is already known
            PaySchedule? pay = await context.PaySchedules.OwnedBy(UserId).AsNoTracking()
                .SingleOrDefaultAsync(cancellationToken);

            if (pay is not null)
            {
                self.FollowPay(pay.Amount);
            }
        }

        await context.SaveChangesAsync(cancellationToken);
        Logger.LogChanged(UserId, "changed their own income for", "household member", self.Id);

        return ToContract(self, []);
    }

    /// <inheritdoc/>
    public async Task<HouseholdMemberRecognitionSaved> UpdateRecognitionAsync(Guid id,
        UpdateHouseholdMemberRecognition request, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        Domain.Household.HouseholdMember householdMember =
            await context.HouseholdMembers.OwnedBy(UserId)
                .SingleOrNotFoundAsync(x => x.Id == id, "household member", cancellationToken);

        RefuseForSelf(householdMember, "Money moved to your own accounts is already recognised.");

        householdMember.ReplaceRecognition(request.PayeeNames, request.LinkedAccounts.Select(static x =>
            AccountIdentifier.Create(x.SortCode, x.Number, null)
            ?? throw new ArgumentException("A linked account needs a sort code and number.", nameof(request))));

        await context.SaveChangesAsync(cancellationToken);
        Logger.LogChanged(UserId, "changed how transfers are recognised for", "household member", id);

        // Applied to the transactions already there now, rather than waiting for the next sync
        await _transferMatchingService.MatchAsync(cancellationToken);

        int recognised = await context.BankTransactions.OwnedBy(UserId)
            .CountAsync(x => x.Transfer != null && x.Transfer.Decision == TransferDecision.Transfer &&
                             x.Transfer.PartnerHouseholdMemberId == id, cancellationToken);

        return new HouseholdMemberRecognitionSaved
        {
            Member = ToContract(householdMember, await UsernamesAsync(context, [householdMember], cancellationToken)),
            RecognisedTransactions = recognised
        };
    }

    /// <inheritdoc/>
    public async Task<bool> DeleteHouseholdMemberAsync(Guid id, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        Domain.Household.HouseholdMember? householdMember = await context.HouseholdMembers.OwnedBy(UserId)
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);

        if (householdMember == null)
        {
            return false;
        }

        RefuseForSelf(householdMember, "You can't be removed from your own household.");
        context.HouseholdMembers.Remove(householdMember);

        // A rule's parts for them become the user's own
        List<Rule> rules = await context.Rules.OwnedBy(UserId).ToListAsync(cancellationToken);

        foreach (Rule rule in rules)
        {
            rule.RemoveHouseholdMember(id);
        }

        await ReturnToTheHouseholdAsync(context, id, cancellationToken);

        await context.SaveChangesAsync(cancellationToken);
        Logger.LogChanged(UserId, "deleted", "household member", id);

        // Their transactions were transfers because of them, so count again or go back to review
        await _transferMatchingService.MatchAsync(cancellationToken);

        return true;
    }

    /// <summary>
    /// Makes everything that belonged to a member who's going the household's as a whole again, in code so each row's
    /// integrity tag is made again.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="householdMemberId">The member who's going.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task ReturnToTheHouseholdAsync(FinanceTrackerContext context, Guid householdMemberId,
        CancellationToken cancellationToken)
    {
        List<IBelongsToHouseholdMember> belonging =
        [
            .. await context.Bills.OwnedBy(UserId).Where(x => x.BelongsToHouseholdMemberId == householdMemberId)
                .ToListAsync(cancellationToken),
            .. await context.Assets.OwnedBy(UserId).Where(x => x.BelongsToHouseholdMemberId == householdMemberId)
                .ToListAsync(cancellationToken),
            .. await context.Debts.OwnedBy(UserId).Where(x => x.BelongsToHouseholdMemberId == householdMemberId)
                .ToListAsync(cancellationToken),
            .. await context.Budgets.OwnedBy(UserId).Where(x => x.BelongsToHouseholdMemberId == householdMemberId)
                .ToListAsync(cancellationToken),
            .. await context.SavingsGoals.OwnedBy(UserId)
                .Where(x => x.BelongsToHouseholdMemberId == householdMemberId)
                .ToListAsync(cancellationToken)
        ];

        foreach (IBelongsToHouseholdMember item in belonging)
        {
            item.BelongTo(null);
        }

        // Rules can say again who a transaction belongs to
        List<BankTransaction> transactions = await context.BankTransactions.OwnedBy(UserId)
            .Where(x => x.BelongsToHouseholdMemberId == householdMemberId)
            .ToListAsync(cancellationToken);

        foreach (BankTransaction transaction in transactions)
        {
            transaction.ForgetBelonging();
        }
    }

    /// <param name="context">The context to work through.</param>
    /// <param name="firstName">Their first name.</param>
    /// <param name="lastName">Their last name.</param>
    /// <param name="exceptId">The one being renamed, which can keep its own name, null for a new one.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="NameTakenException">Someone else in the household has the same first and last name.
    /// </exception>
    private async Task EnsureNameIsFreeAsync(FinanceTrackerContext context, string firstName, string lastName,
        Guid? exceptId, CancellationToken cancellationToken)
    {
        List<Domain.Household.HouseholdMember> existing = await context.HouseholdMembers.OwnedBy(UserId)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        NameCheck.EnsureFree(existing.Select(static x => (x.Id, FullName(x.FirstName, x.LastName))),
            FullName(firstName, lastName), exceptId, NameTakenException.Person);
    }

    /// <summary>
    /// Refuses a change that can't be made to the user's own member.
    /// </summary>
    /// <param name="householdMember">The member being changed.</param>
    /// <param name="reason">Why, as the user reads it.</param>
    /// <exception cref="DomainRuleException">It's the user's own member.</exception>
    private static void RefuseForSelf(Domain.Household.HouseholdMember householdMember, string reason)
    {
        if (householdMember.IsSelf)
        {
            throw new DomainRuleException(reason);
        }
    }

    /// <summary>
    /// The first and last name, trimmed.
    /// </summary>
    /// <param name="firstName">The first name.</param>
    /// <param name="lastName">The last name.</param>
    private static string FullName(string firstName, string lastName) =>
        $"{firstName.Trim()} {lastName.Trim()}".TrimEnd();

    /// <inheritdoc/>
    public async Task<HouseholdMember> LinkHouseholdMemberAsync(Guid id, LinkHouseholdMember request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        Domain.Household.HouseholdMember householdMember =
            await context.HouseholdMembers.OwnedBy(UserId)
                .SingleOrNotFoundAsync(x => x.Id == id, "household member", cancellationToken);

        RefuseForSelf(householdMember, "You can't be linked to someone else.");

        if (request.LinkId is not { } linkId)
        {
            householdMember.UnlinkUser();
            await context.SaveChangesAsync(cancellationToken);
            Logger.LogChanged(UserId, "unlinked", "household member", id);

            // Money to or from their accounts is no longer theirs unless the owner's own recognition says so
            await _transferMatchingService.MatchAsync(cancellationToken);

            return ToContract(householdMember, []);
        }

        // Someone they're linked with, taking their name
        Guid userId = UserId;

        Domain.Sharing.UserLink link = await SharingLinks.AcceptedLinkAsync(context, userId, linkId, cancellationToken)
                                       ?? throw new NotFoundException($"No accepted link {linkId} was found.");

        Guid personId = link.OtherThan(userId);

        FinanceTrackerUser person = await context.Users.AsNoTracking().SingleAsync(x => x.Id == personId,
            cancellationToken);

        bool alreadyAnother = await context.HouseholdMembers.OwnedBy(userId)
            .AnyAsync(x => x.LinkedUserId == personId && x.Id != id, cancellationToken);

        if (alreadyAnother)
        {
            throw new DomainRuleException("Another household member is already that person.");
        }

        string firstName = person.FirstName ?? person.UserName ?? string.Empty;
        string lastName = person.LastName ?? string.Empty;
        await EnsureNameIsFreeAsync(context, firstName, lastName, id, cancellationToken);
        householdMember.LinkToUser(personId, firstName, lastName);

        await NameCheck.SaveKeepingNamesApartAsync(context, NameTakenException.Person, FullName(firstName, lastName),
            cancellationToken);

        Logger.LogChanged(UserId, "linked", "household member", id);

        // Money to or from any of their accounts is theirs now, applied to the transactions already there
        await _transferMatchingService.MatchAsync(cancellationToken);

        return ToContract(householdMember,
            new Dictionary<Guid, string> { [personId] = person.UserName ?? string.Empty });
    }

    /// <summary>
    /// The usernames of the users <paramref name="members"/> are linked to, by user.
    /// </summary>
    /// <param name="context">The context to work through.</param>
    /// <param name="members">The household members.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<Dictionary<Guid, string>> UsernamesAsync(FinanceTrackerContext context,
        List<Domain.Household.HouseholdMember> members, CancellationToken cancellationToken)
    {
        List<Guid> userIds = members.Select(static x => x.LinkedUserId).OfType<Guid>().ToList();

        return await context.Users.AsNoTracking()
            .Where(x => userIds.Contains(x.Id))
            .ToDictionaryAsync(static x => x.Id, static x => x.UserName ?? string.Empty, cancellationToken);
    }

    /// <summary>
    /// A household member as the API sends it.
    /// </summary>
    /// <param name="householdMember">The member.</param>
    /// <param name="usernames">The usernames of the users members are linked to, by user.</param>
    private static HouseholdMember ToContract(Domain.Household.HouseholdMember householdMember,
        Dictionary<Guid, string> usernames) => new()
    {
        Id = householdMember.Id,
        IsYou = householdMember.IsSelf,
        IncomeFollowsPay = householdMember.IncomeFollowsPay,
        FirstName = householdMember.FirstName,
        LastName = householdMember.LastName,
        MonthlyIncome = householdMember.MonthlyIncome,
        PayeeNames = householdMember.PayeeNames.ToList(),
        LinkedAccounts = householdMember.LinkedAccounts
            .Select(static x => new LinkedAccount
            {
                SortCode = x.SortCode ?? string.Empty,
                Number = x.Number ?? string.Empty
            })
            .ToList(),
        LinkedUserId = householdMember.LinkedUserId,
        LinkedUsername = householdMember.LinkedUserId is { } linkedUserId
            ? usernames.GetValueOrDefault(linkedUserId)
            : null
    };
}
