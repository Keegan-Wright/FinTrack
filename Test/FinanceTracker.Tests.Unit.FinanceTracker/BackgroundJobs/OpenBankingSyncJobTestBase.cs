using FinanceTracker.Contracts;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Notifications;
using FinanceTracker.Infrastructure.OpenBanking;
using FinanceTracker.Infrastructure.OpenBanking.Balances;
using FinanceTracker.Infrastructure.OpenBanking.Transfers;
using FinanceTracker.Infrastructure.Rules;
using FinanceTracker.Tests.Unit.Shared;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.FinanceTracker.BackgroundJobs;

public abstract class OpenBankingSyncJobTestBase : InfrastructureTestBase
{
    protected const string Username = "primary";
    protected const string OtherUsername = "secondary";

    /// <summary>
    /// When the jobs run. Midday, so the local day is the same as the UTC one wherever the tests run.
    /// </summary>
    protected static readonly DateTime Now = new(2026, 10, 28, 12, 0, 0, DateTimeKind.Utc);

    protected static readonly DateOnly Today = new(2026, 10, 28);

    private ServiceProvider _services = null!;

    /// <summary>
    /// The user of the scope <see cref="OpenBankingSyncService"/> was last resolved from.
    /// </summary>
    private ICurrentUser? _resolvedFor;

    /// <summary>
    /// The user of the scope <see cref="TransferMatchingService"/> was last resolved from.
    /// </summary>
    private ICurrentUser? _matchingFor;

    /// <summary>
    /// The user of the scope <see cref="BalanceSnapshotService"/> was last resolved from.
    /// </summary>
    private ICurrentUser? _snapshotFor;

    /// <summary>
    /// The user of the scope <see cref="RuleApplicationService"/> was last resolved from.
    /// </summary>
    private ICurrentUser? _rulesFor;

    /// <summary>
    /// The user of the scope a notices service was last resolved from.
    /// </summary>
    private ICurrentUser? _noticesFor;

    protected IOpenBankingSyncService OpenBankingSyncService { get; } = Substitute.For<IOpenBankingSyncService>();
    protected ISyncNotifier SyncNotifier { get; } = Substitute.For<ISyncNotifier>();
    protected ITransferMatchingService TransferMatchingService { get; } = Substitute.For<ITransferMatchingService>();
    protected IBalanceSnapshotService BalanceSnapshotService { get; } = Substitute.For<IBalanceSnapshotService>();
    protected IRuleApplicationService RuleApplicationService { get; } = Substitute.For<IRuleApplicationService>();
    protected ISyncNotices BillNotices { get; } = Substitute.For<ISyncNotices>();
    protected ISyncNotices BudgetNotices { get; } = Substitute.For<ISyncNotices>();
    protected ISyncNotices TransactionNotices { get; } = Substitute.For<ISyncNotices>();
    protected ISyncNotices BalanceNotices { get; } = Substitute.For<ISyncNotices>();
    protected TimeProvider Clock { get; } = new FixedTimeProvider(Now);

    /// <summary>
    /// Scopes the jobs resolve <see cref="OpenBankingSyncService"/> from, with a real <see cref="CurrentUser"/>.
    /// </summary>
    protected IServiceScopeFactory ScopeFactory => _services.GetRequiredService<IServiceScopeFactory>();

    /// <summary>
    /// Each connection synced, with the user the service's scope was acting as at the time.
    /// </summary>
    protected List<(Guid UserId, Guid ConnectionId)> Synced { get; } = [];

    /// <summary>
    /// Each user whose transfers were matched, with how many connections had synced by then.
    /// </summary>
    protected List<(Guid UserId, int SyncedBefore)> Matched { get; } = [];

    /// <summary>
    /// Each user whose balances were snapshot, with the day, when the sync started, how many connections had synced
    /// by then and whether the user's transfers had already been matched.
    /// </summary>
    protected List<(Guid UserId, DateOnly Day, DateTime SyncedFrom, int SyncedBefore, bool AlreadyMatched)> Snapshots
    {
        get;
    } = [];

    /// <summary>
    /// Each user whose rules were applied, with when the sync started and whether the user's transfers had already
    /// been matched.
    /// </summary>
    protected List<(Guid UserId, DateTime SyncedFrom, bool AlreadyMatched)> RulesApplied { get; } = [];

    /// <summary>
    /// Each user told of something, which notices told them, and whether their balances had been snapshot by then.
    /// </summary>
    protected List<(Guid UserId, string Notices, bool AfterSnapshot)> Told { get; } = [];

    /// <summary>
    /// Told after each connection syncs or fails, as the app's own does.
    /// </summary>
    protected ISyncHealth SyncHealth { get; } = Substitute.For<ISyncHealth>();

    [Before(Test)]
    public void SetupOpenBankingService()
    {
        _services = new ServiceCollection()
            .AddCurrentUser()
            .AddScoped(sp =>
            {
                _resolvedFor = sp.GetRequiredService<ICurrentUser>();
                return OpenBankingSyncService;
            })
            .AddScoped(sp =>
            {
                _matchingFor = sp.GetRequiredService<ICurrentUser>();
                return TransferMatchingService;
            })
            .AddScoped(sp =>
            {
                _snapshotFor = sp.GetRequiredService<ICurrentUser>();
                return BalanceSnapshotService;
            })
            .AddScoped(sp =>
            {
                _rulesFor = sp.GetRequiredService<ICurrentUser>();
                return RuleApplicationService;
            })
            .AddScoped(sp => Resolved(sp, BillNotices))
            .AddScoped(sp => Resolved(sp, BudgetNotices))
            .AddScoped(sp => Resolved(sp, TransactionNotices))
            .AddScoped(sp => Resolved(sp, BalanceNotices))
            .AddScoped(_ => SyncHealth)
            .BuildServiceProvider();

        BillNotices.When(x => x.NotifyAsync(Arg.Any<CancellationToken>())).Do(_ => RecordTold("bills"));
        BudgetNotices.When(x => x.NotifyAsync(Arg.Any<CancellationToken>())).Do(_ => RecordTold("budgets"));
        TransactionNotices.When(x => x.NotifyAsync(Arg.Any<CancellationToken>())).Do(_ => RecordTold("payments"));
        BalanceNotices.When(x => x.NotifyAsync(Arg.Any<CancellationToken>())).Do(_ => RecordTold("balances"));

        BalanceSnapshotService
            .When(x => x.SnapshotAsync(Arg.Any<DateOnly>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>()))
            .Do(callInfo =>
            {
                if (_snapshotFor is not null)
                {
                    Guid userId = _snapshotFor.UserId;
                    bool alreadyMatched = Matched.Any(x => x.UserId == userId);
                    Snapshots.Add((userId, callInfo.ArgAt<DateOnly>(0), callInfo.ArgAt<DateTime>(1), Synced.Count,
                        alreadyMatched));
                }
            });

        RuleApplicationService
            .When(x => x.ApplyChangesAsync(Arg.Any<DateTime>(), Arg.Any<CancellationToken>()))
            .Do(callInfo =>
            {
                if (_rulesFor is not null)
                {
                    Guid userId = _rulesFor.UserId;
                    RulesApplied.Add((userId, callInfo.ArgAt<DateTime>(0), Matched.Any(x => x.UserId == userId)));
                }
            });

        TransferMatchingService
            .When(x => x.MatchChangesAsync(Arg.Any<CancellationToken>()))
            .Do(_ =>
            {
                if (_matchingFor is not null)
                {
                    Matched.Add((_matchingFor.UserId, Synced.Count));
                }
            });

        OpenBankingSyncService
            .When(x => x.SyncConnectionAsync(Arg.Any<Guid>(), Arg.Any<SyncTypes>(), Arg.Any<CancellationToken>()))
            .Do(callInfo =>
            {
                // Arranging a substitute's behaviour calls it too, only record calls the job makes through a scope
                if (_resolvedFor is not null)
                {
                    Synced.Add((_resolvedFor.UserId, callInfo.Arg<Guid>()));
                }
            });
    }

    /// <summary>
    /// <paramref name="notices"/>, noting who the scope it's resolved from acts as.
    /// </summary>
    private T Resolved<T>(IServiceProvider services, T notices)
    {
        _noticesFor = services.GetRequiredService<ICurrentUser>();

        return notices;
    }

    private void RecordTold(string notices)
    {
        // Arranging a substitute's behaviour calls it too, only record calls the job makes through a scope
        if (_noticesFor is not null)
        {
            Guid userId = _noticesFor.UserId;
            Told.Add((userId, notices, Snapshots.Any(x => x.UserId == userId)));
        }
    }

    [After(Test)]
    public async Task DisposeServicesAsync() => await _services.DisposeAsync();
}
