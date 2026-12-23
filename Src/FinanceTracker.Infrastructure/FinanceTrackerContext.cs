using FinanceTracker.Domain.Assets;
using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Domain.Calendar;
using FinanceTracker.Domain.Classifications;
using FinanceTracker.Domain.Dashboard;
using FinanceTracker.Domain.Debts;
using FinanceTracker.Domain.Documents;
using FinanceTracker.Domain.EmergencyPacks;
using FinanceTracker.Domain.Forecasting;
using FinanceTracker.Domain.Household;
using FinanceTracker.Domain.Identity;
using FinanceTracker.Domain.Imports;
using FinanceTracker.Domain.MoneyOwed;
using FinanceTracker.Domain.NetWorth;
using FinanceTracker.Domain.NetWorth.Projections;
using FinanceTracker.Domain.Notifications;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Balances;
using FinanceTracker.Domain.OpenBanking.Connections;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.OpenBanking.Transfers;
using FinanceTracker.Domain.PaydayAllocations;
using FinanceTracker.Domain.PayPeriods;
using FinanceTracker.Domain.Places;
using FinanceTracker.Domain.Renewals;
using FinanceTracker.Domain.Rules;
using FinanceTracker.Domain.SavedViews;
using FinanceTracker.Domain.SavingsGoals;
using FinanceTracker.Domain.Search;
using FinanceTracker.Domain.SettleUp;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Domain.TaxYears;
using FinanceTracker.Infrastructure.Backups;
using FinanceTracker.Infrastructure.Common.Encryption;
using FinanceTracker.Infrastructure.Common.Persistence;
using FinanceTracker.Infrastructure.Notifications.Push;
using FinanceTracker.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace FinanceTracker.Infrastructure;

/// <summary>
/// The app's database, Identity's tables with the users' data. Sensitive columns are encrypted, see
/// <see cref="EncryptionService"/>.
/// </summary>
public class FinanceTrackerContext : IdentityDbContext<FinanceTrackerUser, FinanceTrackerRole, Guid>,
    IDesignTimeDbContextFactory<FinanceTrackerContext>,
    IDataProtectionKeyContext,
    IEncryptedContext
{
    /// <summary>
    /// How long a database command may run before it's abandoned.
    /// </summary>
    public const int CommandTimeoutSeconds = 30;

    private readonly IColumnEncryptionService _columnEncryptionService;

    /// <inheritdoc/>
    public IColumnEncryptionService EncryptionService => _columnEncryptionService;

    /// <inheritdoc/>
    /// <remarks>Also what <see cref="AuditingInterceptor"/> stamps audit times from.</remarks>
    public TimeProvider TimeProvider { get; } = TimeProvider.System;

    /// <inheritdoc/>
    public PendingRowIntegrityChecks PendingRowIntegrityChecks { get; } = new();

    /// <inheritdoc/>
    public bool AcceptsOutdatedRowTags { get; set; }

    /// <summary>
    /// Only for the design time tools, to reach <see cref="CreateDbContext"/>.
    /// </summary>
    [Obsolete("Used by design time only")]
#pragma warning disable CS8618 // Only used to reach CreateDbContext, which builds a fully initialised context
    public FinanceTrackerContext()
    {
    }
#pragma warning restore CS8618

    /// <param name="options">EF Core's options.</param>
    /// <param name="columnEncryptionService">Encrypts and decrypts columns.</param>
    /// <param name="timeProvider">The clock.</param>
    [ActivatorUtilitiesConstructor]
    public FinanceTrackerContext(DbContextOptions<FinanceTrackerContext> options,
        IColumnEncryptionService columnEncryptionService, TimeProvider timeProvider) : base(options)
    {
        _columnEncryptionService = columnEncryptionService;
        TimeProvider = timeProvider;
    }


    #region Aggregates

    /// <summary>
    /// Users' connections to their banks.
    /// </summary>
    public DbSet<BankConnection> BankConnections { get; private set; }

    /// <summary>
    /// The accounts and cards synced from the banks.
    /// </summary>
    public DbSet<BankAccount> BankAccounts { get; private set; }

    /// <summary>
    /// The transactions synced from the banks.
    /// </summary>
    public DbSet<BankTransaction> BankTransactions { get; private set; }

    /// <summary>
    /// Users' tags.
    /// </summary>
    public DbSet<CustomClassification> CustomClassifications { get; private set; }

    /// <summary>
    /// Each user's split of money in between needs, wants and savings, one each when changed from 50/30/20.
    /// </summary>
    public DbSet<TagGroupSplit> TagGroupSplits { get; private set; }

    /// <summary>
    /// The names users gave places, see <see cref="PlaceRename"/>.
    /// </summary>
    public DbSet<PlaceRename> PlaceRenames { get; private set; }

    /// <summary>
    /// Money users expect back for their payments, see <see cref="Domain.MoneyOwed.ExpectedMoney"/>.
    /// </summary>
    public DbSet<ExpectedMoney> ExpectedMoney { get; private set; }

    /// <summary>
    /// Photos and PDFs kept with transactions, e.g. receipts and warranty claims, their files kept outside the
    /// database, see <see cref="Domain.Documents.Document"/>.
    /// </summary>
    public DbSet<Document> Documents { get; private set; }

    /// <summary>
    /// Transactions brought in from files, each undone as a whole, see <see cref="TransactionImport"/>.
    /// </summary>
    public DbSet<TransactionImport> TransactionImports { get; private set; }

    /// <summary>
    /// Money that settled up what's owed between users and their household members, see
    /// <see cref="Domain.SettleUp.Settlement"/>.
    /// </summary>
    public DbSet<Settlement> Settlements { get; private set; }

    /// <summary>
    /// Payments users said weren't settling up, see <see cref="Domain.SettleUp.DismissedSettlementPayment"/>.
    /// </summary>
    public DbSet<DismissedSettlementPayment> DismissedSettlementPayments { get; private set; }

    /// <summary>
    /// The transactions page's filters saved under a name, see <see cref="Domain.SavedViews.SavedView"/>.
    /// </summary>
    public DbSet<SavedView> SavedViews { get; private set; }

    /// <summary>
    /// Saved views users pinned to their dashboards, see <see cref="Domain.SavedViews.SavedViewPin"/>.
    /// </summary>
    public DbSet<SavedViewPin> SavedViewPins { get; private set; }

    /// <summary>
    /// Each user's last few searches, see <see cref="Domain.Search.RecentSearches"/>.
    /// </summary>
    public DbSet<RecentSearches> RecentSearches { get; private set; }

    /// <summary>
    /// How each user arranged their dashboard, see <see cref="Domain.Dashboard.DashboardLayout"/>.
    /// </summary>
    public DbSet<DashboardLayout> DashboardLayouts { get; private set; }

    /// <summary>
    /// Changes people made to things others own and share with them, see <see cref="Domain.Sharing.SharingActivity"/>.
    /// </summary>
    public DbSet<SharingActivity> SharingActivities { get; private set; }

    /// <summary>
    /// Users' savings goals.
    /// </summary>
    public DbSet<SavingsGoal> SavingsGoals { get; private set; }

    /// <summary>
    /// Users' budgets.
    /// </summary>
    public DbSet<Budget> Budgets { get; private set; }

    /// <summary>
    /// Money moved between budgets' months.
    /// </summary>
    public DbSet<BudgetMove> BudgetMoves { get; private set; }

    /// <summary>
    /// Users' bills.
    /// </summary>
    public DbSet<Bill> Bills { get; private set; }

    /// <summary>
    /// Repeat payments suggested as bills.
    /// </summary>
    public DbSet<BillSuggestion> BillSuggestions { get; private set; }

    /// <summary>
    /// Users' pay.
    /// </summary>
    public DbSet<PaySchedule> PaySchedules { get; private set; }

    /// <summary>
    /// How each user shares out their payday, one each.
    /// </summary>
    public DbSet<PaydayAllocation> PaydayAllocations { get; private set; }

    /// <summary>
    /// Each user's cash flow forecast settings, one each.
    /// </summary>
    public DbSet<ForecastSettings> ForecastSettings { get; private set; }

    /// <summary>
    /// Each user's tax year allowances, one each once changed.
    /// </summary>
    public DbSet<TaxYearSettings> TaxYearSettings { get; private set; }

    /// <summary>
    /// Each user's net worth projection settings, one each once changed.
    /// </summary>
    public DbSet<ProjectionSettings> ProjectionSettings { get; private set; }

    /// <summary>
    /// Each user's "if something happens to me" pack, the people to contact and its free text.
    /// </summary>
    public DbSet<EmergencyPack> EmergencyPacks { get; private set; }

    /// <summary>
    /// Each user's what ifs saved by name.
    /// </summary>
    public DbSet<ForecastScenario> ForecastScenarios { get; private set; }

    /// <summary>
    /// Each payday's allocation, as it stood and how far it got.
    /// </summary>
    public DbSet<PaydayAllocationMonth> PaydayAllocationMonths { get; private set; }

    /// <summary>
    /// Users' debts.
    /// </summary>
    public DbSet<Debt> Debts { get; private set; }

    /// <summary>
    /// Each user's chosen debt payoff plan, one each once changed.
    /// </summary>
    public DbSet<DebtPayoffSettings> DebtPayoffSettings { get; private set; }

    /// <summary>
    /// What users own that isn't synced, e.g. their home or a pension, see <see cref="Domain.Assets.Asset"/>.
    /// </summary>
    public DbSet<Asset> Assets { get; private set; }

    /// <summary>
    /// What users renew by a date, e.g. insurance or a passport, see <see cref="Domain.Renewals.Renewal"/>.
    /// </summary>
    public DbSet<Renewal> Renewals { get; private set; }

    /// <summary>
    /// Users' calendar events.
    /// </summary>
    public DbSet<CalendarEvent> CalendarEvents { get; private set; }

    /// <summary>
    /// Users' household members.
    /// </summary>
    public DbSet<HouseholdMember> HouseholdMembers { get; private set; }

    /// <summary>
    /// Links between two users who share.
    /// </summary>
    public DbSet<UserLink> UserLinks { get; private set; }

    /// <summary>
    /// What users share through their links.
    /// </summary>
    public DbSet<Share> Shares { get; private set; }

    /// <summary>
    /// How users see what's shared with them.
    /// </summary>
    public DbSet<SharingSettings> SharingSettings { get; private set; }

    /// <summary>
    /// Joint accounts two linked users both connected, merged.
    /// </summary>
    public DbSet<JointAccount> JointAccounts { get; private set; }

    /// <summary>
    /// When each user's transfers were last matched.
    /// </summary>
    public DbSet<TransferMatchCheckpoint> TransferMatchCheckpoints { get; private set; }

    /// <summary>
    /// Each account's closing balance by day.
    /// </summary>
    public DbSet<BalanceSnapshot> BalanceSnapshots { get; private set; }

    /// <summary>
    /// Each user's net worth by day.
    /// </summary>
    public DbSet<NetWorthSnapshot> NetWorthSnapshots { get; private set; }

    /// <summary>
    /// Users' rules.
    /// </summary>
    public DbSet<Rule> Rules { get; private set; }

    /// <summary>
    /// When each user's rules were last applied.
    /// </summary>
    public DbSet<RuleCheckpoint> RuleCheckpoints { get; private set; }

    /// <summary>
    /// What users have been notified of.
    /// </summary>
    public DbSet<Notification> Notifications { get; private set; }

    /// <summary>
    /// The tokens scripts read users' data with.
    /// </summary>
    public DbSet<PersonalAccessToken> PersonalAccessTokens { get; private set; }

    /// <summary>
    /// How users want to be notified.
    /// </summary>
    public DbSet<NotificationSettings> NotificationSettings { get; private set; }

    /// <summary>
    /// The browsers users get push notifications on.
    /// </summary>
    public DbSet<PushDevice> PushDevices { get; private set; }

    #endregion

    /// <summary>
    /// Append only, entries are created through <see cref="BankAccount.RecordSync"/>.
    /// </summary>
    public DbSet<SyncLogEntry> SyncLog { get; private set; }


    /// <summary>
    /// ASP.NET Data Protection's keys, which protect the sign in cookie and antiforgery tokens. Kept here so they
    /// survive redeploys, with their XML encrypted like any other sensitive column.
    /// </summary>
    public DbSet<DataProtectionKey> DataProtectionKeys { get; private set; }

    /// <summary>
    /// The server's key pair that signs push notifications, one row, see <see cref="StoredVapidKeys"/>.
    /// </summary>
    public DbSet<StoredVapidKeys> VapidKeys { get; private set; }

    /// <summary>
    /// The scheduled backup's settings, one row, see <see cref="StoredBackupSettings"/>.
    /// </summary>
    public DbSet<StoredBackupSettings> BackupSettings { get; private set; }

    /// <summary>
    /// How scheduled backups are going, one row, see <see cref="StoredBackupHealth"/>.
    /// </summary>
    public DbSet<StoredBackupHealth> BackupHealth { get; private set; }


    /// <summary>
    /// The version of Identity's tables, the one with passkeys. Identity reads it from the app's settings, see
    /// <see cref="IdentitySchemaOptionsExtensions.UseIdentitySchema"/> for contexts built without them.
    /// </summary>
    public static Version IdentitySchemaVersion { get; } = IdentitySchemaVersions.Version3;

    /// <inheritdoc/>
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.AddInterceptors(AuditingInterceptor.Instance);
        optionsBuilder.UseEncryptedContext();
    }

    /// <inheritdoc/>
    protected override void OnModelCreating(ModelBuilder builder)
    {
        ThrowIfNotIdentitySchema();
        base.OnModelCreating(builder);

        builder.ApplyConfigurationsFromAssembly(typeof(FinanceTrackerContext).Assembly);

        builder.UseEncryption(_columnEncryptionService);
        builder.UseRowIntegrity(IsTaggedType);
    }

    /// <summary>
    /// Whether rows of <paramref name="type"/> carry an integrity tag. The domain's entities, and Identity's tokens
    /// (the authenticator key, recovery codes) and passkeys, which an attacker could otherwise copy or move to sign in
    /// as someone. Not Identity's users, which it writes often and partly outside EF's tracking.
    /// </summary>
    /// <param name="type">The entity's class.</param>
    private static bool IsTaggedType(Type type) =>
        typeof(Domain.Common.Entity).IsAssignableFrom(type)
        || type == typeof(IdentityUserToken<Guid>)
        || type == typeof(IdentityUserPasskey<Guid>);

    /// <summary>
    /// Stops a context building a model without passkeys, which Identity quietly does when it isn't given the schema
    /// version.
    /// </summary>
    /// <exception cref="InvalidOperationException">The context's Identity settings aren't at
    /// <see cref="IdentitySchemaVersion"/>.</exception>
    private void ThrowIfNotIdentitySchema()
    {
        Version? version = this.GetService<IDbContextOptions>().FindExtension<CoreOptionsExtension>()
            ?.ApplicationServiceProvider?.GetService<IOptions<IdentityOptions>>()?.Value.Stores.SchemaVersion;

        if (version != IdentitySchemaVersion)
        {
            throw new InvalidOperationException(
                $"The context's Identity schema version is {version}, not {IdentitySchemaVersion}. Build its " +
                "options with the app's services or UseIdentitySchema().");
        }
    }

    /// <summary>
    /// Design time only, a context for making migrations, not connected to a real database.
    /// </summary>
    /// <param name="args">The design time tools' arguments, unused.</param>
    /// <returns>The context.</returns>
    public FinanceTrackerContext CreateDbContext(string[] args)
    {
        DbContextOptionsBuilder<FinanceTrackerContext> builder =
            new DbContextOptionsBuilder<FinanceTrackerContext>().UseIdentitySchema();

        builder.UseNpgsql("DesignTimeConnectionString", npgsqlDbContextOptionsBuilder =>
        {
            npgsqlDbContextOptionsBuilder.MigrationsAssembly("FinanceTracker.Infrastructure.Migrations");
            npgsqlDbContextOptionsBuilder.EnableRetryOnFailure();
            npgsqlDbContextOptionsBuilder.CommandTimeout(CommandTimeoutSeconds);
        });

        // Migrations only need the model, a throwaway key is enough
        return new FinanceTrackerContext(builder.Options, new ColumnEncryptionService(new EncryptionConfiguration
        {
            Keys = new Dictionary<int, byte[]> { [1] = new byte[EncryptionConfiguration.KeySize] },
            CurrentKeyId = 1
        }), TimeProvider.System);
    }
}
