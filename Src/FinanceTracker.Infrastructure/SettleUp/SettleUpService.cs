using System.Runtime.CompilerServices;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.SettleUp;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.Household;
using FinanceTracker.Domain.SettleUp;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ContractDirection = FinanceTracker.Contracts.SettleUp.SettlementDirection;
using ContractEntry = FinanceTracker.Contracts.SettleUp.SettleUpEntry;
using ContractEntryKind = FinanceTracker.Contracts.SettleUp.SettleUpEntryKind;
using DomainDirection = FinanceTracker.Domain.SettleUp.SettlementDirection;
using DomainEntry = FinanceTracker.Domain.SettleUp.SettleUpEntry;
using DomainEntryKind = FinanceTracker.Domain.SettleUp.SettleUpEntryKind;

namespace FinanceTracker.Infrastructure.SettleUp;

/// <inheritdoc cref="ISettleUpService"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<ISettleUpService>]
public sealed class SettleUpService : ServiceBase<SettleUpService>, ISettleUpService
{
    private readonly TimeProvider _timeProvider;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">The clock, and where the user is.</param>
    public SettleUpService(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<SettleUpService> logger,
        TimeProvider timeProvider) : base(currentUser, financeTrackerContextFactory, logger)
    {
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<SettleUpPerson> GetPeopleAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        List<SettleUpPersonBook> people = await ReadAsync(context, cancellationToken);

        foreach (SettleUpPersonBook person in people.OrderBy(static x => x.Name, StringComparer.CurrentCulture))
        {
            yield return ToContract(person);
        }
    }

    /// <inheritdoc/>
    public async Task<SettleUpPerson> SettleAsync(Guid householdMemberId, RecordSettlement request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        HouseholdMember member = await context.HouseholdMembers.OwnedBy(UserId).AsNoTracking()
            .Where(static x => !x.IsSelf)
            .SingleOrNotFoundAsync(x => x.Id == householdMemberId, "household member", cancellationToken);

        SettleUpPersonBook person = (await ReadAsync(context, cancellationToken))
            .Single(x => x.Member?.Id == member.Id);

        Settlement settlement;

        if (request.TransactionId is { } transactionId)
        {
            // Only a payment offered, so it's theirs, and for how much and which way it went
            SettlementPayment payment = person.Payments.FirstOrDefault(x => x.TransactionId == transactionId)
                                        ?? throw new NotFoundException(
                                            $"No payment {transactionId} with {member.Id} was offered.");

            settlement = new Settlement(UserId, member.Id, payment.Direction, payment.Amount, payment.On,
                payment.TransactionId, Trimmed(request.Note), automatic: false);
        }
        else
        {
            // A linked user keeps the same balance, so only whoever was paid records it, never both
            if (person.IsLinked && request.Direction == ContractDirection.YouPaid)
            {
                throw new DomainRuleException(
                    $"{person.Name} records it when you pay them, so it isn't counted twice.");
            }

            settlement = new Settlement(UserId, member.Id, ToDomain(request.Direction),
                request.Amount.GetValueOrDefault(), request.On ?? _timeProvider.Today, null, Trimmed(request.Note),
                automatic: false);
        }

        context.Settlements.Add(settlement);
        await context.SaveChangesAsync(cancellationToken);
        Logger.LogChanged(UserId, "recorded", "settlement", settlement.Id);

        List<SettleUpPersonBook> people = await ReadAsync(context, cancellationToken);

        return ToContract(people.Single(x => x.Member?.Id == member.Id));
    }

    /// <inheritdoc/>
    public async Task RemoveSettlementAsync(Guid settlementId, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        Settlement settlement = await context.Settlements.OwnedBy(UserId)
            .SingleOrNotFoundAsync(x => x.Id == settlementId, "settlement", cancellationToken);

        context.Settlements.Remove(settlement);
        await context.SaveChangesAsync(cancellationToken);
        Logger.LogChanged(UserId, "removed", "settlement", settlementId);
    }

    /// <inheritdoc/>
    public async Task DismissPaymentAsync(Guid transactionId, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        Guid userId = UserId;

        bool offered = (await ReadAsync(context, cancellationToken))
            .Any(x => x.Payments.Exists(y => y.TransactionId == transactionId));

        if (!offered)
        {
            throw new NotFoundException($"No payment {transactionId} was offered.");
        }

        context.DismissedSettlementPayments.Add(new DismissedSettlementPayment(userId, transactionId));
        await context.SaveChangesAsync(cancellationToken);
        Logger.LogChanged(userId, "dismissed", "settlement payment", transactionId);
    }

    /// <summary>
    /// Everyone the user has a balance with.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private Task<List<SettleUpPersonBook>> ReadAsync(FinanceTrackerContext context,
        CancellationToken cancellationToken) =>
        SettleUpReader.ReadAsync(context, UserId, _timeProvider.LocalTimeZone, _timeProvider.Today,
            cancellationToken);

    /// <summary>
    /// A person as the API sends them.
    /// </summary>
    /// <param name="person">The person.</param>
    private static SettleUpPerson ToContract(SettleUpPersonBook person) => new()
    {
        HouseholdMemberId = person.Member?.Id,
        Name = person.Name,
        Balance = person.Balance,
        IsLinked = person.IsLinked,
        Entries = person.Entries.ConvertAll(ToContract),
        Offers = person.Offers.Select(static x => new SettlementOffer
        {
            TransactionId = x.TransactionId,
            Amount = x.Amount,
            On = x.On,
            Description = x.Description,
            Direction = ToContract(x.Direction)
        }).ToList()
    };

    /// <summary>
    /// An entry as the API sends it.
    /// </summary>
    /// <param name="entry">The entry.</param>
    private static ContractEntry ToContract(DomainEntry entry) => new()
    {
        Kind = entry.Kind switch
        {
            DomainEntryKind.YouShared => ContractEntryKind.YouShared,
            DomainEntryKind.TheyShared => ContractEntryKind.TheyShared,
            DomainEntryKind.TheyPaid => ContractEntryKind.TheyPaid,
            _ => ContractEntryKind.YouPaid
        },
        Amount = entry.Amount,
        On = entry.On,
        Description = entry.Description,
        Note = entry.Note,
        TransactionId = entry.TransactionId,
        SettlementId = entry.SettlementId,
        FromTheirSide = entry.FromTheirSide,
        Automatic = entry.Automatic
    };

    /// <summary>
    /// A direction as the API sends it.
    /// </summary>
    /// <param name="direction">The direction.</param>
    private static ContractDirection ToContract(DomainDirection direction) =>
        direction == DomainDirection.TheyPaid ? ContractDirection.TheyPaid : ContractDirection.YouPaid;

    /// <summary>
    /// A direction as the domain has it.
    /// </summary>
    /// <param name="direction">The direction.</param>
    private static DomainDirection ToDomain(ContractDirection direction) =>
        direction == ContractDirection.TheyPaid ? DomainDirection.TheyPaid : DomainDirection.YouPaid;

    /// <summary>
    /// A note trimmed, null when it's blank.
    /// </summary>
    /// <param name="note">The note.</param>
    private static string? Trimmed(string? note)
    {
        if (string.IsNullOrWhiteSpace(note))
        {
            return null;
        }

        return note.Trim();
    }
}
