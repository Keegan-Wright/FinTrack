using FinanceTracker.Contracts.EmergencyPacks;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using DomainEmergencyPack = FinanceTracker.Domain.EmergencyPacks.EmergencyPack;
using DomainPackContact = FinanceTracker.Domain.EmergencyPacks.PackContact;

namespace FinanceTracker.Infrastructure.EmergencyPacks;

/// <summary>
/// Keeps the current user's pack, one row each, made the first time they save something.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IEmergencyPackStore>]
public sealed class EmergencyPackStore : ServiceBase<EmergencyPackStore>, IEmergencyPackStore
{
    /// <param name="currentUser">The signed in user.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    public EmergencyPackStore(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<EmergencyPackStore> logger)
        : base(currentUser, financeTrackerContextFactory, logger)
    {
    }

    /// <inheritdoc/>
    public async Task<EmergencyPack> GetAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        DomainEmergencyPack? pack = await context.EmergencyPacks.AsNoTracking().OwnedBy(UserId)
            .SingleOrDefaultAsync(cancellationToken);

        if (pack is null)
        {
            return new EmergencyPack();
        }

        return ToContract(pack);
    }

    /// <inheritdoc/>
    public async Task<EmergencyPack> SaveAsync(SaveEmergencyPack pack, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pack);

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        DomainEmergencyPack saved = await ForUserAsync(context, cancellationToken);
        saved.ChangeNotes(pack.Notes);

        saved.ReplaceContacts(pack.Contacts.Select(static x =>
            new DomainPackContact(x.Name, x.Role, x.Phone, x.Email)));

        await context.SaveChangesAsync(cancellationToken);
        Logger.LogChanged(UserId, "saved", "emergency pack", saved.Id);

        return ToContract(saved);
    }

    /// <inheritdoc/>
    public async Task MadeAsync(DateOnly day, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        DomainEmergencyPack pack = await ForUserAsync(context, cancellationToken);
        pack.Made(day);
        await context.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// The user's pack, added to <paramref name="context"/> when they have none yet.
    /// </summary>
    /// <param name="context">The context to save through.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<DomainEmergencyPack> ForUserAsync(FinanceTrackerContext context,
        CancellationToken cancellationToken)
    {
        DomainEmergencyPack? pack = await context.EmergencyPacks.OwnedBy(UserId)
            .SingleOrDefaultAsync(cancellationToken);

        if (pack is not null)
        {
            return pack;
        }

        pack = new DomainEmergencyPack(UserId);
        context.EmergencyPacks.Add(pack);

        return pack;
    }

    /// <summary>
    /// The pack as the API gives it.
    /// </summary>
    /// <param name="pack">The user's pack.</param>
    private static EmergencyPack ToContract(DomainEmergencyPack pack) => new()
    {
        Notes = pack.Notes,
        Contacts = pack.Contacts.Select(static x => new PackContact
        {
            Name = x.Name,
            Role = x.Role,
            Phone = x.Phone,
            Email = x.Email
        }).ToList(),
        LastMadeOn = pack.LastMadeOn,
        RemindOn = pack.RemindOn
    };
}
