using FinanceTracker.Contracts;
using FinanceTracker.Contracts.OtherApps;
using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Domain.Classifications;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Rules;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.OtherApps;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Fakers;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.OtherApps;

public class AppExporterTests : InfrastructureTestBase
{
    private const string Username = "primary";
    private const string OtherUsername = "secondary";

    private static readonly DateTime Now = new(2026, 12, 26, 12, 0, 0, DateTimeKind.Utc);

    [Before(Test)]
    public async Task SeedAsync()
    {
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankConnectionScenario.WithConnection("other-bank", OtherUsername))
            .Do(s => s.BankAccountScenario.WithAccount("current", "bank", (userId, connectionId) =>
            {
                BankAccount account = new(userId, connectionId, "acc-current", "TRANSACTION", "Current", "GBP");
                account.UpdateBalance(500m, 500m, Now);

                return account;
            }))
            .Do(s => s.BankAccountScenario.WithAccount("theirs", "other-bank", (userId, connectionId) =>
                new BankAccount(userId, connectionId, "acc-theirs", "TRANSACTION", "Theirs", "GBP")))
            .Do(s => s.ClassificationScenario.WithClassification("groceries", Username, "Groceries"))
            .Do(s => s.ClassificationScenario.WithClassification("fun", Username, "Fun"))
            .Do(s => s.TransactionScenario.WithTaggedTransactions("current",
            [
                new TaggedTransaction(Details("CORNER SHOP", -12.50m, isPending: false), "groceries"),
                new TaggedTransaction(Details("NOT YET", -3m, isPending: true), null)
            ]))
            .Do(s => s.TransactionScenario.WithTransactions("theirs", [Details("SECRET", -1m, isPending: false)]));
    }

    [Test]
    public async Task WriteAsync_Actual_HasTheUsersSettledTransactionsAndBalance()
    {
        // Act
        AppData data = await ExportAsync(OtherApp.Actual);

        // Assert
        AppTransaction transaction = data.Accounts.Single().Transactions.Single();

        using (Assert.Multiple())
        {
            await Assert.That(data.Accounts.Single().Name).IsEqualTo("Current");
            await Assert.That((transaction.Description, transaction.Amount)).IsEqualTo(("CORNER SHOP", -12.50m));
            await Assert.That(transaction.Tags).IsEquivalentTo(["Groceries"]);
        }
    }

    [Test]
    public async Task WriteAsync_Ynab_StartsAtTheBalanceBeforeTheFirstTransaction()
    {
        // Arrange
        using MemoryStream file = new();

        // Act
        await BuildSubject().WriteAsync(OtherApp.Ynab, file, CancellationToken);

        // Assert
        await Assert.That(YnabFileTests.Text(file.ToArray(), "accounts/Current.csv")).Contains(
            "2026-12-03,Starting Balance,,,512.50");
    }

    [Test]
    [Arguments(OtherApp.Actual, 1, 2)]
    [Arguments(OtherApp.Firefly, 2, 2)]
    [Arguments(OtherApp.Ynab, 1, 2)]
    public async Task SummariseAsync_SaysWhatGoesAndWhatDoesnt(OtherApp app, int budgets, int rules)
    {
        // Arrange
        await SeedPlansAsync();

        // Act
        AppExportSummary summary = await BuildSubject().SummariseAsync(app, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That((summary.AccountCount, summary.TransactionCount)).IsEqualTo((1, 1));
            await Assert.That((summary.BudgetCount, summary.RuleCount)).IsEqualTo((budgets, rules));
            await Assert.That(summary.LeftOut.Select(static x => x.Name)).Contains("Trip");

            await Assert.That(summary.LeftOut).Contains(static x =>
                x.Name == "Bank's own" && x.Reason == "It looks at the bank's own category, which only FinTrack has");

            await Assert.That(summary.PartRules.Single().Without).IsEqualTo("say whether it's a transfer");
        }
    }

    /// <summary>
    /// A budget by tag, one for an account and a one-off, and a rule that goes whole, one in part and one not at all.
    /// </summary>
    private async Task SeedPlansAsync()
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        Guid userId = Scenario.UserMappings[Username];
        Guid accountId = Scenario.AccountMappings["current"];
        BudgetMonth month = new(2026, 12);

        CustomClassification groceries = await context.CustomClassifications
            .SingleAsync(x => x.Id == Scenario.ClassificationMappings["groceries"], CancellationToken);

        context.Budgets.AddRange(
            new Budget(userId, "Food", [groceries.Id], [], 200m, month, RolloverMode.None),
            new Budget(userId, "Current only", [], [accountId], 900m, month, RolloverMode.None),
            new Budget(userId, "Trip", [groceries.Id], [],
                new OneOffBudgetDetails(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 20),
                    new DateOnly(2026, 12, 1), 300m, keepsOutOfMonthly: false)));

        RuleCondition shop = new(RuleField.Description, RuleOperator.Contains, "shop");

        context.Rules.AddRange(
            new Rule(userId, "Whole", 0, RuleMatchMode.All, [shop], [RuleAction.AddTag(groceries)]),
            new Rule(userId, "Part", 1, RuleMatchMode.All, [shop],
                [RuleAction.AddTag(groceries), RuleAction.MarkNotATransfer()]),
            new Rule(userId, "Bank's own", 2, RuleMatchMode.All,
                [new RuleCondition(RuleField.Category, RuleOperator.Equals, "PURCHASE")],
                [RuleAction.AddTag(groceries)]));

        await context.SaveChangesAsync(CancellationToken);
    }

    private async Task<AppData> ExportAsync(OtherApp app)
    {
        using MemoryStream file = new();
        await BuildSubject().WriteAsync(app, file, CancellationToken);

        return AppFiles.Read(file.ToArray(), null, DateOnly.FromDateTime(Now));
    }

    private static TransactionDetails Details(string description, decimal amount, bool isPending) =>
        new TransactionDetailsFaker().Generate() with
        {
            Description = description,
            Amount = amount,
            OccurredAt = new DateTime(2026, 12, 3, 9, 0, 0, DateTimeKind.Utc),
            IsPending = isPending,
            Metadata = TransactionMetadata.None
        };

    private AppExporter BuildSubject()
    {
        ICurrentUser currentUser = CurrentUserFor(Username);

        return new AppExporter(currentUser, DbContextFactory, new AccountScope(currentUser),
            new FixedTimeProvider(Now, TimeZoneInfo.Utc));
    }
}
