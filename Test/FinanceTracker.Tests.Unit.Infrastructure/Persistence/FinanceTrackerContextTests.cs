using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.Debts;
using FinanceTracker.Domain.Household;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Connections;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.OpenBanking.Transfers;
using FinanceTracker.Domain.SavingsGoals;
using FinanceTracker.Infrastructure;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Tests.Unit.Infrastructure.Persistence;

public class FinanceTrackerContextTests : InfrastructureTestBase
{
    private const string Username = "primary";
    private const string OtherUsername = "secondary";

    [Test]
    public async Task EncryptedProperties_RoundTripThroughTheDatabase()
    {
        // Arrange
        DateTime goalDate = new(2027, 6, 1, 0, 0, 0, DateTimeKind.Utc);

        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.SavingsGoalScenario.WithSavingsGoal("budget", Username, userId =>
                new SavingsGoal(userId, "Encrypted Budget", 77.25m, 3, 500, goalDate)));

        // Act
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        SavingsGoal loaded = await context.SavingsGoals.SingleAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(loaded.Name).IsEqualTo("Encrypted Budget");
            await Assert.That(loaded.Saved).IsEqualTo(77.25m);
            await Assert.That(loaded.TargetDate).IsEqualTo(goalDate);
            await Assert.That(loaded.TargetDate!.Value.Kind).IsEqualTo(DateTimeKind.Utc);
        }
    }

    [Test]
    public async Task EncryptedProperties_AreStoredAsCiphertext()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.SavingsGoalScenario.WithSavingsGoal("budget", Username, userId =>
                new SavingsGoal(userId, "Secret Budget", 1, 1, 1, null)));

        // Act
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        string stored = await context.Database
            .SqlQueryRaw<string>("SELECT \"Name\" AS \"Value\" FROM \"SavingsGoals\"")
            .SingleAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(stored).DoesNotContain("Secret");
            await Assert.That(stored).StartsWith("1:");
            await Assert.That(ColumnEncryptionService.Decrypt<string>(stored)).IsEqualTo("Secret Budget");
        }
    }

    [Test]
    public async Task EncryptedCollectionsBytesAndEnums_RoundTripThroughTheDatabase()
    {
        // Arrange
        byte[] logo = [1, 2, 3, 255];
        DateTime occurredAt = new(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);

        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username, userId =>
                new BankConnection(userId, "ob-bank", "Bank", "code", ["accounts", "balance"], logo, DateTime.UtcNow,
                    DateTime.UtcNow.AddDays(90))))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.TransactionScenario.WithTransaction("payment", "main", new TransactionDetails("ext-1", "Payment",
                TransactionType.Credit, "CREDIT", 12.34m, "GBP", occurredAt, true, ["Food", "Bills"],
                TransactionMetadata.None, false)));

        // Act
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        BankConnection connection = await context.BankConnections.SingleAsync(CancellationToken);
        BankTransaction transaction = await context.BankTransactions.SingleAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(connection.Logo).IsEquivalentTo(logo);
            await Assert.That(connection.Syncing.Scopes).IsEquivalentTo(["accounts", "balance"]);
            await Assert.That(transaction.Type).IsEqualTo(TransactionType.Credit);
            await Assert.That(transaction.Amount).IsEqualTo(12.34m);
            await Assert.That(transaction.OccurredAt).IsEqualTo(occurredAt);
            await Assert.That(transaction.ProviderClassifications).IsEquivalentTo(["Food", "Bills"]);
        }
    }

    [Test]
    public async Task BankConnectionWithoutALogo_ReadsBackAnEmptyOne()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username, userId =>
                new BankConnection(userId, "ob-bank", "Bank", "code", ["accounts"], [], DateTime.UtcNow,
                    DateTime.UtcNow.AddDays(90))));

        // Act
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        BankConnection connection = await context.BankConnections.SingleAsync(CancellationToken);

        // Assert
        await Assert.That(connection.Logo).IsNotNull().And.IsEmpty();
    }

    [Test]
    public async Task BankConnectionWithoutALogo_SavedAgain_KeepsAnEmptyOne()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username, userId =>
                new BankConnection(userId, "ob-bank", "Bank", "code", ["accounts"], [], DateTime.UtcNow,
                    DateTime.UtcNow.AddDays(90))));

        // Act, as re-tagging a row writes its encrypted values again
        await using (FinanceTrackerContext writer = await DbContextFactory.CreateDbContextAsync(CancellationToken))
        {
            BankConnection loaded = await writer.BankConnections.SingleAsync(CancellationToken);
            writer.Entry(loaded).Property(x => x.Logo).IsModified = true;
            await writer.SaveChangesAsync(CancellationToken);
        }

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        BankConnection connection = await context.BankConnections.SingleAsync(CancellationToken);
        await Assert.That(connection.Logo).IsNotNull().And.IsEmpty();
    }

    [Test]
    public async Task BankConnectionSyncPaused_IsEncryptedAndRoundTrips()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username, userId =>
            {
                BankConnection paused = new(userId, "ob-bank", "Bank", "code", ["accounts"], [], DateTime.UtcNow,
                    DateTime.UtcNow.AddDays(90));
                paused.PauseSync();
                return paused;
            }));

        // Act
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        string stored = await context.Database
            .SqlQueryRaw<string>("SELECT \"SyncPaused\" AS \"Value\" FROM \"BankConnections\"")
            .SingleAsync(CancellationToken);

        BankConnection connection = await context.BankConnections.SingleAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(stored).DoesNotContain("true");
            await Assert.That(stored).StartsWith("1:");
            await Assert.That(connection.SyncPaused).IsTrue();
        }
    }

    [Test]
    public async Task OneOffBudget_IsEncryptedAndRoundTrips()
    {
        // Arrange
        OneOffBudgetDetails details = new(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 14),
            new DateOnly(2026, 2, 1), 1500m, true);

        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BudgetScenario.WithBudget("trip", Username, userId =>
                new Budget(userId, "Trip", [], [Guid.NewGuid()], details)));

        // Act
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        string stored = await context.Database
            .SqlQueryRaw<string>("SELECT \"OneOff_Total\" AS \"Value\" FROM \"Budgets\"")
            .SingleAsync(CancellationToken);

        Budget trip = await context.Budgets.SingleAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(stored).DoesNotContain("1500");
            await Assert.That(stored).StartsWith("1:");
            await Assert.That(trip.OneOff).IsEqualTo(details);
        }
    }

    [Test]
    public async Task MonthlyBudget_ReadsBackWithoutAOneOff()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BudgetScenario.WithBudget("monthly", Username));

        // Act
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        Budget monthly = await context.Budgets.SingleAsync(CancellationToken);

        // Assert
        await Assert.That(monthly.IsOneOff).IsFalse();
    }

    [Test]
    public async Task HouseholdMemberPayeeNamesAndLinkedAccounts_AreEncryptedAndRoundTrip()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.HouseholdMemberScenario.WithHouseholdMember("partner", Username))
            .Do(s => s.HouseholdMemberScenario.WithPayeeName("partner", "J Smith"))
            .Do(s => s.HouseholdMemberScenario.WithLinkedAccount("partner", "112233", "12345678"))
            .Do(s => s.HouseholdMemberScenario.WithLinkedAccount("partner", "220040", "20589674"));

        // Act
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        HouseholdMember member = await context.HouseholdMembers.SingleAsync(CancellationToken);

        string storedLinkedAccounts = await context.Database
            .SqlQueryRaw<string>("SELECT \"LinkedAccounts\" AS \"Value\" FROM \"HouseholdMembers\"")
            .SingleAsync(CancellationToken);

        string storedPayeeNames = await context.Database
            .SqlQueryRaw<string>("SELECT \"PayeeNames\" AS \"Value\" FROM \"HouseholdMembers\"")
            .SingleAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(member.PayeeNames).IsEquivalentTo(["J Smith"]);

            await Assert.That(member.LinkedAccounts).IsEquivalentTo([
                AccountIdentifier.Create("112233", "12345678", null)!,
                AccountIdentifier.Create("220040", "20589674", null)!
            ]);

            await Assert.That(storedLinkedAccounts).Contains("\"Number\":\"1:");
            await Assert.That(storedLinkedAccounts).DoesNotContain("12345678");
            await Assert.That(storedPayeeNames).DoesNotContain("Smith");
        }
    }

    [Test]
    public async Task HouseholdMember_SavedBeforePayeeNamesExisted_LoadsWithNone()
    {
        // Arrange, the migration gives members already saved an empty column
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.HouseholdMemberScenario.WithHouseholdMember("partner", Username));

        await using (FinanceTrackerContext writer = await DbContextFactory.CreateDbContextAsync(CancellationToken))
        {
            await writer.Database.ExecuteSqlRawAsync("UPDATE \"HouseholdMembers\" SET \"PayeeNames\" = ''",
                CancellationToken);
        }

        // Act
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        HouseholdMember member = await context.HouseholdMembers.SingleAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(member.PayeeNames).IsEmpty();
            await Assert.That(member.Recognises("J Smith", null)).IsFalse();
        }
    }

    [Test]
    public async Task AccessTokens_AreEncryptedAndRoundTrip()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankConnectionScenario.WithAccessToken("bank", token: "plain-token",
                refreshToken: "plain-refresh"));

        // Act
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        BankConnection connection = await context.BankConnections
            .Include(x => x.Authorisations)
            .ThenInclude(x => x.AccessTokens)
            .SingleAsync(CancellationToken);

        string storedToken = await context.Database
            .SqlQueryRaw<string>("SELECT \"Token\" AS \"Value\" FROM \"AccessTokens\"")
            .SingleAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(connection.Syncing.ActiveToken!.Token).IsEqualTo("plain-token");
            await Assert.That(connection.Syncing.ActiveToken.RefreshToken).IsEqualTo("plain-refresh");
            await Assert.That(storedToken).IsNotEqualTo("plain-token");
        }
    }

    [Test]
    public async Task Bills_AndTheirPayments_RoundTripThroughTheDatabase()
    {
        // Arrange
        DateTime paidAt = new(2026, 2, 10, 9, 0, 0, DateTimeKind.Utc);

        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.TransactionScenario.WithTransaction("payment", "main", new TransactionDetails("ext-1",
                "Streamco", TransactionType.Debit, "PURCHASE", -12.99m, "GBP", paidAt, false, [],
                TransactionMetadata.None, false)))
            .Do(s => s.BillScenario.WithBill("streaming", Username, "main", (userId, accountId) =>
            {
                Bill bill = new(userId, accountId, "Streaming", "Streamco", BillFrequency.Monthly, 9.99m,
                    new DateOnly(2026, 1, 10), BillSource.Manual);
                bill.ChangeAmount(12.99m, new DateOnly(2026, 2, 11));
                bill.ChangeTolerance(2.5m);
                bill.End(new DateOnly(2026, 6, 30));
                return bill;
            }));

        Guid billId = Scenario.BillMappings["streaming"];

        await using (FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken))
        {
            BankTransaction transaction = await context.BankTransactions.SingleAsync(CancellationToken);
            transaction.DecideBillPayment(BillPayment.Matched(billId, paidAt));
            await context.SaveChangesAsync(CancellationToken);
        }

        // Act
        await using FinanceTrackerContext verificationContext =
            await DbContextFactory.CreateDbContextAsync(CancellationToken);

        Bill loaded = await verificationContext.Bills.SingleAsync(CancellationToken);

        BankTransaction paid = await verificationContext.BankTransactions
            .SingleAsync(x => x.BillPayment!.BillId == billId, CancellationToken);

        string storedName = await verificationContext.Database
            .SqlQueryRaw<string>("SELECT \"Name\" AS \"Value\" FROM \"Bills\"")
            .SingleAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(loaded.Name).IsEqualTo("Streaming");
            await Assert.That(loaded.Payee).IsEqualTo("Streamco");
            await Assert.That(loaded.Frequency).IsEqualTo(BillFrequency.Monthly);
            await Assert.That(loaded.StartsOn).IsEqualTo(new DateOnly(2026, 1, 10));
            await Assert.That(loaded.EndedOn).IsEqualTo(new DateOnly(2026, 6, 30));
            await Assert.That(loaded.TolerancePercent).IsEqualTo(2.5m);
            await Assert.That(loaded.ExpectedOn(new DateOnly(2026, 2, 10))).IsEqualTo(9.99m);
            await Assert.That(loaded.ExpectedOn(new DateOnly(2026, 3, 10))).IsEqualTo(12.99m);
            await Assert.That(paid.BillPayment!.Source).IsEqualTo(DecisionSource.Matcher);
            await Assert.That(storedName).DoesNotContain("Streaming");
        }
    }

    [Test]
    public async Task SaveChanges_StampsCreatedOnAddAndUpdatedOnModify()
    {
        // Arrange
        DateTime beforeAdd = DateTime.UtcNow;

        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.DebtScenario.WithDebt("loan", Username));

        Guid debtId = Scenario.DebtMappings["loan"];

        // Act
        Debt added;

        await using (FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken))
        {
            added = await context.Debts.SingleAsync(x => x.Id == debtId, CancellationToken);
        }

        DateTime beforeUpdate = DateTime.UtcNow;

        await using (FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken))
        {
            Debt debt = await context.Debts.SingleAsync(x => x.Id == debtId, CancellationToken);
            debt.Rename("Renamed");
            await context.SaveChangesAsync(CancellationToken);
        }

        await using FinanceTrackerContext verificationContext =
            await DbContextFactory.CreateDbContextAsync(CancellationToken);

        Debt updated = await verificationContext.Debts.SingleAsync(x => x.Id == debtId, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(added.Created).IsGreaterThanOrEqualTo(beforeAdd);
            await Assert.That(added.Updated).IsNull();
            await Assert.That(updated.Created).IsEqualTo(added.Created);
            await Assert.That(updated.Updated).IsNotNull();
            await Assert.That(updated.Updated!.Value).IsGreaterThanOrEqualTo(beforeUpdate);
        }
    }

    [Test]
    public async Task SaveChanges_SyncBringsAMerchantName_StampsUpdated()
    {
        // Arrange, the bank fills the merchant in on a later sync, which rules and transfer matching should see
        TransactionDetails details = PaymentDetails();
        Guid transactionId = await SeedPaymentAsync(details);

        // Act
        await using (FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken))
        {
            BankTransaction transaction =
                await context.BankTransactions.SingleAsync(x => x.Id == transactionId, CancellationToken);

            transaction.UpdateFromSync(details with
            {
                Metadata = TransactionMetadata.None with { MerchantName = "Placeholder Cafe" }
            });

            await context.SaveChangesAsync(CancellationToken);
        }

        // Assert
        await Assert.That((await LoadTransactionAsync(transactionId)).Updated).IsNotNull();
    }

    [Test]
    public async Task SaveChanges_OnlyATransferDecision_LeavesUpdated()
    {
        // Arrange, the app's own decisions aren't changes the rules and transfer matching runs look for
        Guid transactionId = await SeedPaymentAsync(PaymentDetails());

        // Act
        bool decided;

        await using (FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken))
        {
            BankTransaction transaction =
                await context.BankTransactions.SingleAsync(x => x.Id == transactionId, CancellationToken);

            decided = transaction.DecideTransfer(
                TransferInfo.FromRule(TransferDecision.Transfer, Guid.NewGuid(), DateTime.UtcNow));

            await context.SaveChangesAsync(CancellationToken);
        }

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(decided).IsTrue();
            await Assert.That((await LoadTransactionAsync(transactionId)).Updated).IsNull();
        }
    }

    [Test]
    public async Task SaveChanges_Synchronous_StampsCreatedAndUpdated()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username));
        Guid userId = Scenario.UserMappings[Username];
        DateTime before = DateTime.UtcNow;

        // Act
        Guid debtId;

        using (FinanceTrackerContext context = DbContextFactory.CreateDbContext())
        {
            Debt debt = new(userId, "Loan", null, 1000m, new DateOnly(2026, 1, 1), 0m, 10m);
            context.Debts.Add(debt);
            context.SaveChanges();

            debt.Rename("Renamed");
            context.SaveChanges();
            debtId = debt.Id;
        }

        // Assert
        await using FinanceTrackerContext verificationContext =
            await DbContextFactory.CreateDbContextAsync(CancellationToken);

        Debt loaded = await verificationContext.Debts.SingleAsync(x => x.Id == debtId, CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(loaded.Created).IsGreaterThanOrEqualTo(before);
            await Assert.That(loaded.Updated).IsNotNull();
        }
    }

    [Test]
    public async Task SyncLog_RoundTripsThroughTheDatabase()
    {
        // Arrange
        DateTime occurredAt = new(2026, 2, 3, 4, 5, 6, DateTimeKind.Utc);

        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.BankAccountScenario.WithSyncLog("main", SyncType.Transactions, occurredAt));

        // Act
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        SyncLogEntry entry = await context.SyncLog.SingleAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(entry.AccountId).IsEqualTo(Scenario.AccountMappings["main"]);
            await Assert.That(entry.Type).IsEqualTo(SyncType.Transactions);
            await Assert.That(entry.OccurredAt.Ticks).IsEqualTo(occurredAt.Ticks);
        }
    }

    [Test]
    public async Task OwnedBy_ReturnsOnlyTheUsersAggregates()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.DebtScenario.WithDebt("mine", Username))
            .Do(s => s.DebtScenario.WithDebt("theirs", OtherUsername));

        // Act
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        List<Guid> owned = await context.Debts.OwnedBy(Scenario.UserMappings[Username])
            .Select(x => x.Id)
            .ToListAsync(CancellationToken);

        // Assert
        await Assert.That(owned).IsEquivalentTo([Scenario.DebtMappings["mine"]]);
    }

    [Test]
    public async Task DeletingUser_CascadesToTheirData()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankConnectionScenario.WithAccessToken("bank"))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.BankAccountScenario.WithStandingOrders("main",
                new Shared.Fakers.StandingOrderDetailsFaker().Generate()))
            .Do(s => s.TransactionScenario.WithTransactions("main", 2))
            .Do(s => s.ClassificationScenario.WithClassification("tag", Username))
            .Do(s => s.SavingsGoalScenario.WithSavingsGoal("budget", Username))
            .Do(s => s.DebtScenario.WithDebt("loan", Username))
            .Do(s => s.HouseholdMemberScenario.WithHouseholdMember("partner", Username))
            .Do(s => s.DebtScenario.WithDebt("their-loan", OtherUsername));

        // Act
        await using (FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken))
        {
            Guid userId = Scenario.UserMappings[Username];
            context.Users.Remove(await context.Users.SingleAsync(x => x.Id == userId, CancellationToken));
            await context.SaveChangesAsync(CancellationToken);
        }

        // Assert
        await using FinanceTrackerContext verificationContext =
            await DbContextFactory.CreateDbContextAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(await verificationContext.BankConnections.CountAsync(CancellationToken)).IsEqualTo(0);
            await Assert.That(await verificationContext.Set<AccessToken>().CountAsync(CancellationToken)).IsEqualTo(0);
            await Assert.That(await verificationContext.BankAccounts.CountAsync(CancellationToken)).IsEqualTo(0);
            await Assert.That(await verificationContext.BankTransactions.CountAsync(CancellationToken)).IsEqualTo(0);

            await Assert.That(await verificationContext.CustomClassifications.CountAsync(CancellationToken))
                .IsEqualTo(0);

            await Assert.That(await verificationContext.SavingsGoals.CountAsync(CancellationToken)).IsEqualTo(0);
            await Assert.That(await verificationContext.HouseholdMembers.CountAsync(CancellationToken)).IsEqualTo(0);

            await Assert.That(await verificationContext.Debts.Select(x => x.Id).ToListAsync(CancellationToken))
                .IsEquivalentTo([Scenario.DebtMappings["their-loan"]]);
        }
    }

    [Test]
    public async Task BankConnections_SameProviderForDifferentUsers_IsAllowed()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.BankConnectionScenario.WithConnection("mine", Username, userId =>
                new BankConnection(userId, "ob-same", "Bank", "code", [], [1], DateTime.UtcNow,
                    DateTime.UtcNow.AddDays(90))));

        // Act
        await Scenario.BankConnectionScenario.WithConnection("theirs", OtherUsername, userId =>
            new BankConnection(userId, "ob-same", "Bank", "code", [], [1], DateTime.UtcNow,
                DateTime.UtcNow.AddDays(90)));

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        await Assert.That(await context.BankConnections.CountAsync(CancellationToken)).IsEqualTo(2);
    }

    [Test]
    public async Task BankTransactions_ExternalIdIsUniquePerAccount()
    {
        // Arrange
        TransactionDetails details = new Shared.Fakers.TransactionDetailsFaker().Generate();

        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.TransactionScenario.WithTransaction("first", "main", details));

        // Act & Assert
        await Assert.ThrowsAsync<DbUpdateException>(() =>
            Scenario.TransactionScenario.WithTransaction("duplicate", "main", details));
    }

    [Test]
    public async Task EncryptedCollections_ChangedInPlace_Persist()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username, userId =>
                new BankConnection(userId, "ob-bank", "Bank", "code", ["accounts"], [1], DateTime.UtcNow,
                    DateTime.UtcNow.AddDays(90))));

        // Act
        await using (FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken))
        {
            BankConnection connection = await context.BankConnections.SingleAsync(CancellationToken);

            connection.Authorise(BankAggregator.TrueLayer, "ob-bank", "code", ["accounts", "transactions"],
                DateTime.UtcNow, DateTime.UtcNow.AddDays(90));

            await context.SaveChangesAsync(CancellationToken);
        }

        // Assert
        await using FinanceTrackerContext verificationContext =
            await DbContextFactory.CreateDbContextAsync(CancellationToken);

        BankConnection loaded = await verificationContext.BankConnections.SingleAsync(CancellationToken);
        await Assert.That(loaded.Syncing.Scopes).IsEquivalentTo(["accounts", "transactions"]);
    }

    [Test]
    public async Task EncryptedCollections_Unchanged_DoNotMarkTheAggregateModified()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.TransactionScenario.WithTransaction("payment", "main",
                new Shared.Fakers.TransactionDetailsFaker().Generate() with { ProviderClassifications = ["Food"] }));

        // Act
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        BankConnection connection = await context.BankConnections.SingleAsync(CancellationToken);
        BankTransaction transaction = await context.BankTransactions.SingleAsync(CancellationToken);
        context.ChangeTracker.DetectChanges();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(context.Entry(connection).State).IsEqualTo(EntityState.Unchanged);
            await Assert.That(context.Entry(transaction).State).IsEqualTo(EntityState.Unchanged);
        }
    }

    [Test]
    public async Task CustomClassifications_RemovedFromTransactionCollectionPersist()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.ClassificationScenario.WithClassification("tag", Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.TransactionScenario.WithTransaction("payment", "main"))
            .Do(s => s.TransactionScenario.WithCustomClassification("payment", "tag"));

        Guid transactionId = Scenario.TransactionMappings["payment"];

        // Act
        await using (FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken))
        {
            BankTransaction transaction =
                await context.BankTransactions.SingleAsync(x => x.Id == transactionId, CancellationToken);

            transaction.Unclassify(Scenario.ClassificationMappings["tag"]);
            await context.SaveChangesAsync(CancellationToken);
        }

        // Assert
        await using FinanceTrackerContext verificationContext =
            await DbContextFactory.CreateDbContextAsync(CancellationToken);

        BankTransaction loaded = await verificationContext.BankTransactions.SingleAsync(x => x.Id == transactionId,
            CancellationToken);

        await Assert.That(loaded.CustomClassificationIds.Count).IsEqualTo(0);
    }

    private static TransactionDetails PaymentDetails() =>
        new("ext-1", "Payment", TransactionType.Debit, "PURCHASE", -12.34m, "GBP",
            new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc), false, ["Food"], TransactionMetadata.None, false);

    private async Task<Guid> SeedPaymentAsync(TransactionDetails details)
    {
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.TransactionScenario.WithTransaction("payment", "main", details));

        return Scenario.TransactionMappings["payment"];
    }

    private async Task<BankTransaction> LoadTransactionAsync(Guid transactionId)
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        return await context.BankTransactions.SingleAsync(x => x.Id == transactionId, CancellationToken);
    }
}
