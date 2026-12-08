using System.Runtime.CompilerServices;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.MoneyOwed;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.MoneyOwed;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Common.Persistence;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Infrastructure.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinanceTracker.Infrastructure.MoneyOwed;

/// <inheritdoc cref="IMoneyOwedService"/>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IMoneyOwedService>]
public sealed class MoneyOwedService : ServiceBase<MoneyOwedService>, IMoneyOwedService
{
    /// <summary>
    /// The most money in offered to choose from when ticking one off.
    /// </summary>
    public const int MaxChoices = 20;

    private readonly TimeProvider _timeProvider;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="timeProvider">The clock, and where the user is.</param>
    public MoneyOwedService(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<MoneyOwedService> logger,
        TimeProvider timeProvider)
        : base(currentUser, financeTrackerContextFactory, logger)
    {
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<OwedMoney> GetOwedAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        List<ExpectedMoney> all = await context.ExpectedMoney.OwnedBy(UserId).AsNoTracking()
            .ToListAsync(cancellationToken);

        DateOnly today = _timeProvider.Today;

        Dictionary<Guid, string> backDescriptions = await BackDescriptionsAsync(context, all, cancellationToken);

        IEnumerable<ExpectedMoney> waiting = all.Where(static x => !x.IsBack).OrderBy(static x => x.DueOn);
        IEnumerable<ExpectedMoney> back = all.Where(static x => x.IsBack).OrderByDescending(static x => x.BackOn);
        foreach (ExpectedMoney expected in waiting.Concat(back))
        {
            yield return ToContract(expected, today, backDescriptions);
        }
    }

    /// <inheritdoc/>
    public async Task<OwedMoney> ExpectAsync(ExpectMoneyBack request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        AccountsInView view = await AccountScope.ResolveAllForAsync(context, UserId, cancellationToken);
        BankTransaction payment = await context.BankTransactions.InView(view).AsNoTracking()
                                      .SingleOrDefaultAsync(x => x.Id == request.TransactionId, cancellationToken)
                                  ?? throw new NotFoundException("No payment the user can see was found.");

        TimeZoneInfo timeZone = _timeProvider.LocalTimeZone;
        DateOnly paidOn = payment.OccurredAt.LocalDayIn(timeZone);
        decimal amount = request.Amount ?? -payment.Amount;
        DateOnly dueOn = request.DueOn ?? paidOn.AddDays(ExpectedMoney.DefaultDays);

        // Asking again for the same payment changes what's expected rather than adding another
        ExpectedMoney? expected = await context.ExpectedMoney.OwnedBy(UserId)
            .SingleOrDefaultAsync(x => x.TransactionId == payment.Id, cancellationToken);

        if (expected is null)
        {
            expected = new ExpectedMoney(UserId, payment, paidOn, amount, request.From, dueOn);
            context.ExpectedMoney.Add(expected);
        }
        else
        {
            expected.Change(amount, request.From, dueOn);
        }

        await context.SaveChangesAsync(cancellationToken);
        Logger.LogChangedTheir(UserId, "expected", "money back");

        // It may already have come in, e.g. a refund marked after it arrived
        await MoneyBackWatch.TickOffWhatCameAsync(context, UserId, timeZone, cancellationToken);
        Dictionary<Guid, string> backDescriptions = await BackDescriptionsAsync(context, [expected],
            cancellationToken);

        return ToContract(expected, _timeProvider.Today, backDescriptions);
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<MoneyInChoice> GetMoneyInAsync(Guid id,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        ExpectedMoney expected = await context.ExpectedMoney.OwnedBy(UserId).AsNoTracking()
            .SingleOrNotFoundAsync(x => x.Id == id, "money expected back", cancellationToken);

        TimeZoneInfo timeZone = _timeProvider.LocalTimeZone;

        IReadOnlyList<ITransactionFacts> choices = await ChoicesForAsync(context, expected, cancellationToken);

        foreach (ITransactionFacts moneyIn in choices.Take(MaxChoices))
        {
            yield return new MoneyInChoice
            {
                TransactionId = moneyIn.Id,
                Description = moneyIn.Description,
                Amount = moneyIn.Amount,
                On = moneyIn.OccurredAt.LocalDayIn(timeZone)
            };
        }
    }

    /// <inheritdoc/>
    public async Task TickOffAsync(Guid id, TickOffMoneyBack request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        ExpectedMoney expected = await context.ExpectedMoney.OwnedBy(UserId)
            .SingleOrNotFoundAsync(x => x.Id == id, "money expected back", cancellationToken);

        if (request.TransactionId is { } moneyInId)
        {
            IReadOnlyList<ITransactionFacts> choices = await ChoicesForAsync(context, expected, cancellationToken);
            ITransactionFacts moneyIn = choices.FirstOrDefault(x => x.Id == moneyInId)
                                        ?? throw new DomainRuleException(
                                            "That money in can't have brought this back.");
            expected.CameBack(moneyIn.Id, moneyIn.OccurredAt.LocalDayIn(_timeProvider.LocalTimeZone));
        }
        else
        {
            expected.TickedOff(_timeProvider.Today);
        }

        await context.SaveChangesAsync(cancellationToken);
        Logger.LogChangedTheir(UserId, "ticked off", "money back");
    }

    /// <inheritdoc/>
    public async Task RemoveAsync(Guid id, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        ExpectedMoney expected = await context.ExpectedMoney.OwnedBy(UserId)
            .SingleOrNotFoundAsync(x => x.Id == id, "money expected back", cancellationToken);

        context.ExpectedMoney.Remove(expected);
        await context.SaveChangesAsync(cancellationToken);
        Logger.LogChangedTheir(UserId, "removed", "money expected back");
    }

    /// <summary>
    /// The money in the user could say brought back <paramref name="expected"/>, see
    /// <see cref="MoneyBackMatcher.ChoicesFor"/>. Money in that brought back anything else isn't among it.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="expected">What the user expects back.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<IReadOnlyList<ITransactionFacts>> ChoicesForAsync(FinanceTrackerContext context,
        ExpectedMoney expected, CancellationToken cancellationToken)
    {
        List<ExpectedMoney> others = await context.ExpectedMoney.OwnedBy(UserId).AsNoTracking()
            .Where(x => x.Id != expected.Id)
            .ToListAsync(cancellationToken);

        List<TransactionFacts> transactions = await MoneyBackWatch.ReadTransactionsFromAsync(context, UserId,
            expected.PaidOn, cancellationToken);

        return MoneyBackMatcher.ChoicesFor(expected, transactions, MoneyBackWatch.UsedBy(others),
            _timeProvider.LocalTimeZone);
    }

    /// <summary>
    /// What the bank called the money in that brought back each of <paramref name="expected"/>, by its id. Money in
    /// the user can no longer see isn't there.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="expected">The money expected back.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<Dictionary<Guid, string>> BackDescriptionsAsync(FinanceTrackerContext context,
        IEnumerable<ExpectedMoney> expected, CancellationToken cancellationToken)
    {
        List<Guid> ids = expected.Where(static x => x.BackTransactionId is not null)
            .Select(static x => x.BackTransactionId!.Value)
            .ToList();

        if (ids.Count == 0)
        {
            return [];
        }

        AccountsInView view = await AccountScope.ResolveAllForAsync(context, UserId, cancellationToken);

        return await context.BankTransactions.InView(view).AsNoTracking()
            .Where(x => ids.Contains(x.Id))
            .Select(static x => new { x.Id, x.Description })
            .ToDictionaryAsync(static x => x.Id, static x => x.Description, cancellationToken);
    }

    /// <summary>
    /// What the API returns for <paramref name="expected"/>.
    /// </summary>
    /// <param name="expected">The money expected back.</param>
    /// <param name="today">Today where the user is.</param>
    /// <param name="backDescriptions">What the bank called the money in that brought things back, by its id.</param>
    private static OwedMoney ToContract(ExpectedMoney expected, DateOnly today,
        Dictionary<Guid, string> backDescriptions)
    {
        string? backDescription = null;

        if (expected.BackTransactionId is { } backTransactionId)
        {
            backDescription = backDescriptions.GetValueOrDefault(backTransactionId);
        }

        return new OwedMoney
        {
            Id = expected.Id,
            TransactionId = expected.TransactionId,
            Description = expected.Description,
            PaidOn = expected.PaidOn,
            Paid = expected.Paid,
            Amount = expected.Amount,
            From = expected.From,
            DueOn = expected.DueOn,
            BackOn = expected.BackOn,
            BackTransactionId = expected.BackTransactionId,
            BackDescription = backDescription,
            TickedOff = expected.IsBack && expected.BackTransactionId is null,
            IsLate = expected.IsLate(today)
        };
    }
}
