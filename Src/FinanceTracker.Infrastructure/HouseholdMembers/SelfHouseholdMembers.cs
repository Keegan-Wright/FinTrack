using FinanceTracker.Domain.Household;
using FinanceTracker.Domain.Identity;
using FinanceTracker.Domain.PayPeriods;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.HouseholdMembers;

/// <inheritdoc cref="ISelfHouseholdMembers"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<ISelfHouseholdMembers>]
public sealed class SelfHouseholdMembers : ISelfHouseholdMembers
{
    private readonly IDbContextFactory<FinanceTrackerContext> _financeTrackerContextFactory;
    private readonly ILogger<SelfHouseholdMembers> _logger;

    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    public SelfHouseholdMembers(IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory,
        ILogger<SelfHouseholdMembers> logger)
    {
        _financeTrackerContextFactory = financeTrackerContextFactory;
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task EnsureForAsync(Guid userId, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await _financeTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        FinanceTrackerUser user = await context.Users.AsNoTracking()
            .SingleAsync(x => x.Id == userId, cancellationToken);

        await EnsureAsync(context, user, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task EnsureForEveryoneAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await _financeTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        List<FinanceTrackerUser> withoutSelf = await context.Users.AsNoTracking()
            .Where(user => !context.HouseholdMembers.Any(member => member.UserId == user.Id && member.IsSelf))
            .ToListAsync(cancellationToken);

        foreach (FinanceTrackerUser user in withoutSelf)
        {
            await EnsureAsync(context, user, cancellationToken);
        }
    }

    /// <summary>
    /// Adds <paramref name="user"/> to their household, or makes the member they added for themselves by hand them.
    /// Their income is filled in from their pay when it's already been found.
    /// </summary>
    private async Task EnsureAsync(FinanceTrackerContext context, FinanceTrackerUser user,
        CancellationToken cancellationToken)
    {
        List<HouseholdMember> members = await context.HouseholdMembers.OwnedBy(user.Id)
            .ToListAsync(cancellationToken);

        if (members.Any(static x => x.IsSelf))
        {
            return;
        }

        (string firstName, string lastName) = NamesOf(user);
        string wanted = NameBlindIndex.Normalise($"{firstName} {lastName}");

        HouseholdMember? sameName = members.FirstOrDefault(x =>
            NameBlindIndex.Normalise($"{x.FirstName} {x.LastName}") == wanted);

        HouseholdMember self;
        string how;

        if (sameName is null)
        {
            self = HouseholdMember.ForSelf(user.Id, firstName, lastName);
            context.HouseholdMembers.Add(self);
            how = "as a new member";
        }
        else if (sameName.LinkedUserId is null)
        {
            sameName.BecomeSelf(firstName, lastName);
            self = sameName;
            how = "from the member they'd added for themselves";
        }
        else
        {
            _logger.LogSelfMemberNameTaken(user.Id);

            return;
        }

        PaySchedule? pay = await context.PaySchedules.OwnedBy(user.Id).AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);

        if (pay is not null)
        {
            self.FollowPay(pay.Amount);
        }

        await context.SaveChangesAsync(cancellationToken);
        _logger.LogSelfMemberAdded(user.Id, how);
    }

    /// <summary>
    /// The user's names, their username in place of a first name a sign in provider didn't give.
    /// </summary>
    private static (string FirstName, string LastName) NamesOf(FinanceTrackerUser user)
    {
        string firstName = user.FirstName;

        if (string.IsNullOrWhiteSpace(firstName))
        {
            firstName = user.UserName ?? user.Id.ToString();
        }

        return (firstName, user.LastName ?? string.Empty);
    }
}
