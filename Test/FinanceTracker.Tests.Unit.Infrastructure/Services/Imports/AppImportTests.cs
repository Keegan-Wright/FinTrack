using System.Text;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.OtherApps;
using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Domain.Classifications;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.Imports;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.OpenBanking.Transfers;
using FinanceTracker.Domain.Rules;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Bills;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Documents;
using FinanceTracker.Infrastructure.Imports;
using FinanceTracker.Infrastructure.OpenBanking.Balances;
using FinanceTracker.Infrastructure.OpenBanking.Transfers;
using FinanceTracker.Infrastructure.OtherApps;
using FinanceTracker.Infrastructure.PaydayAllocations;
using FinanceTracker.Infrastructure.PayPeriods;
using FinanceTracker.Infrastructure.Rules;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Tests.Unit.Infrastructure.Services.OtherApps;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Fakers;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Imports;

/// <summary>
/// Bringing another app's whole export over, see <see cref="ImportsService.ImportFromAppAsync"/>.
/// </summary>
public class AppImportTests : InfrastructureTestBase
{
    private const string Username = "primary";
    private const string OtherUsername = "secondary";

    private static readonly DateTime Now = new(2026, 12, 26, 12, 0, 0, DateTimeKind.Utc);
    private static readonly byte[] Export = ActualWriter.Write(AppDataSamples.Full(OtherApp.Actual), AppDataSamples.Today);

    private readonly IRuleApplicationService _rules = Substitute.For<IRuleApplicationService>();
    private readonly IBalanceSnapshotService _balances = Substitute.For<IBalanceSnapshotService>();

    [Before(Test)]
    public async Task SeedAsync()
    {
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankConnectionScenario.WithConnection("other-bank", OtherUsername))
            .Do(s => s.BankAccountScenario.WithAccount("everyday", "bank", (userId, connectionId) =>
                new BankAccount(userId, connectionId, "acc-everyday", "TRANSACTION", "My Everyday", "GBP")))
            .Do(s => s.BankAccountScenario.WithAccount("savings", "bank", (userId, connectionId) =>
                new BankAccount(userId, connectionId, "acc-savings", "SAVINGS", "SAVINGS", "GBP")))
            .Do(s => s.BankAccountScenario.WithAccount("theirs", "other-bank", (userId, connectionId) =>
                new BankAccount(userId, connectionId, "acc-theirs", "TRANSACTION", "Theirs", "GBP")));
    }

    [Test]
    public async Task Preview_MatchesAccountsByName_AndSavesNothing()
    {
        // Act
        AppImportPreview preview = await PreviewAsync(null);

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(preview.App).IsEqualTo(OtherApp.Actual);

            await Assert.That(preview.Accounts.Select(static x => (x.Name, x.AccountId, x.NewCount))).IsEquivalentTo(
            [
                ("Everyday", (Guid?)Scenario.AccountMappings["everyday"], 4),
                ("Savings", (Guid?)Scenario.AccountMappings["savings"], 1)
            ]);

            await Assert.That(preview.NewTags).IsEquivalentTo(
                ["Pay", "Groceries", "Big-shop", "Going out"]);

            await Assert.That(preview.Budgets).Count().IsEqualTo(2);
            await Assert.That(preview.Rules).Count().IsEqualTo(6);
            await Assert.That(await context.BankTransactions.AnyAsync(CancellationToken)).IsFalse();
            await Assert.That(await context.CustomClassifications.AnyAsync(CancellationToken)).IsFalse();
        }
    }

    [Test]
    public async Task Import_BringsEverythingOver()
    {
        // Act
        AppImportResult result = await ImportAsync(new AppImportOptions());

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        List<BankTransaction> transactions = await context.BankTransactions.ToListAsync(CancellationToken);
        Dictionary<Guid, string> tags = await TagsAsync(context);
        BankTransaction shop = transactions.Single(static x => x.Description == "EXAMPLE SHOP 123");
        BankTransaction split = transactions.Single(static x => x.Description == "EXAMPLE MARKET");
        List<Budget> budgets = await context.Budgets.ToListAsync(CancellationToken);
        List<Rule> rules = await context.Rules.ToListAsync(CancellationToken);
        Rule wages = rules.Single(static x => x.Name == "EXAMPLE LTD as Pay");

        using (Assert.Multiple())
        {
            await Assert.That((result.Added, result.Tagged, result.Tags, result.Budgets, result.Rules))
                .IsEqualTo((5, 0, 4, 2, 6));

            await Assert.That(shop.CustomClassificationIds.Select(x => tags[x])).IsEquivalentTo(
                ["Groceries", "Big-shop"]);

            await Assert.That(shop.Note).IsEqualTo("for the week");

            await Assert.That(split.Splits.Select(x => (x.Amount, tags[x.TagId!.Value]))).IsEquivalentTo(
                [(-10m, "Groceries"), (-20m, "Going out")]);

            await Assert.That(transactions.All(static x => x.Transfer is null)).IsTrue();
            await Assert.That(await context.TransactionImports.CountAsync(CancellationToken)).IsEqualTo(2);

            await Assert.That(budgets.Single(static x => x.Name == "Groceries").FirstMonth)
                .IsEqualTo(new BudgetMonth(2026, 12));

            await Assert.That(rules.Select(static x => x.Order).Order()).IsEquivalentTo([0, 1, 2, 3, 4, 5]);

            await Assert.That(wages.Conditions).Contains(x =>
                x.Field == RuleField.Account && x.Value == Scenario.AccountMappings["everyday"].ToString());
        }

        await _balances.Received(1).RebuildHistoryAsync(Scenario.AccountMappings["everyday"], CancellationToken);
        await _balances.Received(1).RebuildHistoryAsync(Scenario.AccountMappings["savings"], CancellationToken);
    }

    [Test]
    public async Task Import_Again_HasNothingToDo()
    {
        // Arrange
        await ImportAsync(new AppImportOptions());

        // Act
        Task Import() => ImportAsync(new AppImportOptions());

        // Assert
        await Assert.That(Import).Throws<DomainRuleException>().WithMessage("There's nothing new to bring over.");
    }

    [Test]
    public async Task Import_IntoASyncedAccount_TagsWhatsThere_LeavingTheUsersOwnTags()
    {
        // Arrange, the shop and the market came from the bank, and the user has tagged the wages
        await Scenario.Do(s => s.ClassificationScenario.WithClassification("groceries", Username, "groceries"))
            .Do(s => s.ClassificationScenario.WithClassification("mine", Username, "Mine"))
            .Do(s => s.TransactionScenario.WithTaggedTransactions("everyday",
            [
                new TaggedTransaction(Synced("tx-1", "EXAMPLE SHOP 123", -12.34m, 3), null),
                new TaggedTransaction(Synced("tx-2", "EXAMPLE MARKET", -30m, 4), null),
                new TaggedTransaction(Synced("tx-3", "EXAMPLE LTD WAGES", 1500m, 2), "mine")
            ]));

        // Act
        AppImportResult result = await ImportAsync(new AppImportOptions());

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        List<BankTransaction> transactions = await context.BankTransactions.ToListAsync(CancellationToken);
        Dictionary<Guid, string> tags = await TagsAsync(context);
        BankTransaction shop = transactions.Single(static x => x.ExternalId == "tx-1");

        using (Assert.Multiple())
        {
            await Assert.That((result.Added, result.Tagged)).IsEqualTo((2, 2));

            await Assert.That(shop.CustomClassificationIds.Select(x => tags[x])).IsEquivalentTo(
                ["groceries", "Big-shop"]);

            await Assert.That(shop.ImportId).IsNull();
            await Assert.That(transactions.Single(static x => x.ExternalId == "tx-2").Splits).Count().IsEqualTo(2);

            await Assert.That(transactions.Single(static x => x.ExternalId == "tx-3").CustomClassificationIds
                .Select(x => tags[x])).IsEquivalentTo(["Mine"]);
        }
    }

    [Test]
    public async Task Import_LeavingAnAccountOut_MarksTransfersToIt_AndLeavesItsRulesOut()
    {
        // Arrange, only the savings account
        AppImportOptions options = new() { AccountIds = [null, Scenario.AccountMappings["savings"]] };

        // Act
        AppImportPreview preview = await PreviewAsync(options);
        await ImportAsync(options);

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        BankTransaction transaction = await context.BankTransactions.SingleAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(transaction.Transfer?.Decision).IsEqualTo(TransferDecision.Transfer);

            await Assert.That(preview.RulesLeftOut.Single().Reason)
                .IsEqualTo("It's about an account that isn't coming over");
        }
    }

    [Test]
    public async Task Preview_WithoutBudgetsAndRules_StillListsThem_WithoutTheirTags()
    {
        // Act
        AppImportPreview preview = await PreviewAsync(new AppImportOptions
        {
            AccountIds = [null, null], IncludeBudgets = false, IncludeRules = false
        });

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(preview.Budgets).Count().IsEqualTo(2);
            await Assert.That(preview.NewTags).IsEmpty();
        }
    }

    [Test]
    public async Task Import_ABudgetAndRuleTheUserHas_AreLeftOut()
    {
        // Arrange
        await ImportAsync(new AppImportOptions { AccountIds = [null, null] });

        // Act
        AppImportPreview preview = await PreviewAsync(null);

        // Assert, the rule about an account couldn't come the first time
        using (Assert.Multiple())
        {
            await Assert.That(preview.Budgets).IsEmpty();

            await Assert.That(preview.BudgetsLeftOut.Select(static x => x.Reason).Distinct())
                .IsEquivalentTo(["You already have one with this name"]);

            await Assert.That(preview.Rules.Single().Name).IsEqualTo("EXAMPLE LTD as Pay");
        }
    }

    [Test]
    public async Task Import_IntoSomeoneElsesAccount_IsNotFound()
    {
        // Act
        Task Import() => ImportAsync(new AppImportOptions { AccountIds = [Scenario.AccountMappings["theirs"], null] });

        // Assert
        await Assert.That(Import).Throws<NotFoundException>();
    }

    [Test]
    public async Task Import_TwoIntoOneAccount_IsRefused()
    {
        // Arrange
        Guid everyday = Scenario.AccountMappings["everyday"];

        // Act
        Task Import() => ImportAsync(new AppImportOptions { AccountIds = [everyday, everyday] });

        // Assert
        await Assert.That(Import).Throws<DomainRuleException>()
            .WithMessage("Choose a different account for each of the export's.");
    }

    [Test]
    public async Task Undo_TakesOneAccountsTransactionsBackOut()
    {
        // Arrange
        await ImportAsync(new AppImportOptions());
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        Guid everyday = Scenario.AccountMappings["everyday"];
        TransactionImport import = await context.TransactionImports.SingleAsync(x => x.AccountId == everyday, CancellationToken);

        // Act
        await BuildSubject().UndoImportAsync(import.Id, CancellationToken);

        // Assert
        await Assert.That(await context.BankTransactions.CountAsync(CancellationToken)).IsEqualTo(1);
    }

    private async Task<Dictionary<Guid, string>> TagsAsync(FinanceTrackerContext context) =>
        (await context.CustomClassifications.ToListAsync(CancellationToken))
        .ToDictionary(static x => x.Id, static x => x.Tag);

    private static TransactionDetails Synced(string externalId, string description, decimal amount, int day) =>
        new TransactionDetailsFaker().Generate() with
        {
            ExternalId = externalId,
            Description = description,
            Amount = amount,
            OccurredAt = new DateTime(2026, 11, day, 9, 0, 0, DateTimeKind.Utc),
            IsPending = false,
            Metadata = TransactionMetadata.None
        };

    private Task<AppImportPreview> PreviewAsync(AppImportOptions? options) =>
        BuildSubject().PreviewAppImportAsync("export.zip", new MemoryStream(Export), options, CancellationToken);

    private Task<AppImportResult> ImportAsync(AppImportOptions options) =>
        BuildSubject().ImportFromAppAsync("export.zip", new MemoryStream(Export), options, CancellationToken);

    private ImportsService BuildSubject()
    {
        ICurrentUser currentUser = CurrentUserFor(Username);

        return new ImportsService(currentUser, DbContextFactory, NullLogger<ImportsService>.Instance,
            new AccountScope(currentUser), new FixedTimeProvider(Now, TimeZoneInfo.Utc), _rules,
            Substitute.For<ITransferMatchingService>(), Substitute.For<IBillSyncService>(),
            Substitute.For<IPaySyncService>(), Substitute.For<IPaydayAllocationSyncService>(), _balances,
            Substitute.For<IDocumentFileStore>());
    }
}
