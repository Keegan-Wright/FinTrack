using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Notifications;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PaydayAllocationMonth = FinanceTracker.Domain.PaydayAllocations.PaydayAllocationMonth;

namespace FinanceTracker.Infrastructure.Notifications;

/// <summary>
/// Tells the current user when payday's money has arrived and their payday allocation has lines to move.
/// </summary>
/// <remarks>
/// Works from the Payday allocation page's own figures, so what's said matches what's shown. Keyed by the payday, so
/// it's said once each payday.
/// </remarks>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<ISyncNotices>]
public sealed class PaydayAllocationNotices : ServiceBase<PaydayAllocationNotices>, ISyncNotices
{
    /// <summary>
    /// Where the payday allocation is dealt with.
    /// </summary>
    public const string PaydayAllocationLink = "PaydayAllocation";

    private readonly IPaydayAllocationService _paydayAllocationService;
    private readonly INotifier _notifier;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="paydayAllocationService">Gives this payday's allocation.</param>
    /// <param name="notifier">Raises notifications.</param>
    public PaydayAllocationNotices(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory,
        ILogger<PaydayAllocationNotices> logger, IPaydayAllocationService paydayAllocationService,
        INotifier notifier)
        : base(currentUser, financeTrackerContextFactory, logger)
    {
        _paydayAllocationService = paydayAllocationService;
        _notifier = notifier;
    }

    /// <inheritdoc/>
    public async Task NotifyAsync(CancellationToken cancellationToken)
    {
        YourPaydayAllocation allocation = await _paydayAllocationService.GetAllocationAsync(cancellationToken);

        if (!allocation.IsSetUp || allocation.Payday is not { } payday)
        {
            return;
        }

        // Before the money arrives the amount is only expected, and once every line is done there's nothing to do
        if (payday.IsExpected || payday.IsDone)
        {
            return;
        }

        int toMove = ToMove(payday);

        if (toMove == 0)
        {
            return;
        }

        string amount = NoticeText.Money(payday.Amount);

        await _notifier.NotifyWithAmountsAsync(NotificationKind.PaydayAllocationReady,
            Key(payday.PayDay), $"Payday, {amount} to share out", "Payday, your allocation is ready",
            Message(payday, toMove), PaydayAllocationLink, cancellationToken);
    }

    /// <summary>
    /// Which payday it's about, so each payday is said once.
    /// </summary>
    /// <param name="payDay">The payday.</param>
    public static string Key(DateOnly payDay) => $"payday-allocation:{PaydayAllocationMonth.KeyFor(payDay)}";

    /// <summary>
    /// How many transfers there are still to make for a household's pay, otherwise how many lines have money to move.
    /// </summary>
    /// <param name="payday">This payday worked out.</param>
    private static int ToMove(AllocatedPayday payday)
    {
        if (payday.Transfers.Count > 0)
        {
            return payday.Transfers.Count(static x => x.Progress == AllocationLineProgress.Waiting);
        }

        return payday.Lines.Count(static x => x.Progress == AllocationLineProgress.Waiting);
    }

    /// <summary>
    /// What there is to do, as many as there are, e.g. <c>3 lines to move</c> or <c>2 transfers to make</c>.
    /// </summary>
    /// <param name="payday">This payday worked out.</param>
    /// <param name="toMove">How many there are.</param>
    private static string ToDo(AllocatedPayday payday, int toMove)
    {
        if (payday.Transfers.Count > 0)
        {
            string transfers = toMove == 1 ? "1 transfer" : $"{toMove} transfers";

            return $"{transfers} to make";
        }

        string lines = toMove == 1 ? "1 line" : $"{toMove} lines";

        return $"{lines} to move";
    }

    /// <summary>
    /// How many lines have money to move, and how short the lines are when the money doesn't cover them, e.g.
    /// <c>The money is in, 3 lines to move. £284.33 short of what the lines ask.</c>
    /// </summary>
    /// <param name="payday">This payday worked out.</param>
    /// <param name="toMove">How many lines have money to move.</param>
    private static string Message(AllocatedPayday payday, int toMove)
    {
        string message = $"The money is in, {ToDo(payday, toMove)}.";

        if (payday.ShortBy > 0)
        {
            message += $" {NoticeText.Money(payday.ShortBy)} short of what the lines ask.";
        }

        return message;
    }
}
