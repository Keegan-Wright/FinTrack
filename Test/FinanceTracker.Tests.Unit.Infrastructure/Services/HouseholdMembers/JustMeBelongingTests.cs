using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Bills;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Bills;
using FinanceTracker.Infrastructure.HouseholdMembers;
using FinanceTracker.Infrastructure.OpenBanking.Transfers;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Infrastructure.Transactions;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Fakers;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using DomainBill = FinanceTracker.Domain.Bills.Bill;
using DomainBillFrequency = FinanceTracker.Domain.Bills.BillFrequency;
using DomainBillSource = FinanceTracker.Domain.Bills.BillSource;
using DomainHouseholdMember = FinanceTracker.Domain.Household.HouseholdMember;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.HouseholdMembers;

/// <summary>
/// What Just me keeps of what belongs to someone in the household. The user has a bill and a transaction of their own,
/// one each for the household as a whole, and one each that belong to Sam, who lives with them.
/// </summary>
public class JustMeBelongingTests : InfrastructureTestBase
{
    private const string Username = "primary";
    private static readonly DateTime Now = new(2026, 12, 14, 12, 0, 0, DateTimeKind.Utc);

    [Before(Test)]
    public async Task SeedAsync()
    {
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.HouseholdMemberScenario.WithSelf("you", Username))
            .Do(s => s.HouseholdMemberScenario.WithHouseholdMember("sam", Username,
                static userId => new DomainHouseholdMember(userId, "Sam", "Example", 1000m)))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("current", "bank", static (userId, connectionId) =>
                new BankAccount(userId, connectionId, "current-1", "TRANSACTION", "Current", "GBP")))
            .Do(s => s.BillScenario.WithBill("household", Username, "current", (userId, accountId) =>
                Bill(userId, accountId, "Broadband", null)))
            .Do(s => s.BillScenario.WithBill("mine", Username, "current", (userId, accountId) =>
                Bill(userId, accountId, "My phone", Scenario.HouseholdMemberMappings["you"])))
            .Do(s => s.BillScenario.WithBill("sams", Username, "current", (userId, accountId) =>
                Bill(userId, accountId, "Sam's phone", Scenario.HouseholdMemberMappings["sam"])))
            .Do(s => s.TransactionScenario.WithTransaction("household-spend", "current"))
            .Do(s => s.TransactionScenario.WithTransaction("my-spend", "current"))
            .Do(s => s.TransactionScenario.WithTransaction("sams-spend", "current"));

        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        BankTransaction mine = await context.BankTransactions
            .SingleAsync(x => x.Id == Scenario.TransactionMappings["my-spend"], CancellationToken);

        mine.BelongTo(Scenario.HouseholdMemberMappings["you"]);

        BankTransaction sams = await context.BankTransactions
            .SingleAsync(x => x.Id == Scenario.TransactionMappings["sams-spend"], CancellationToken);

        sams.BelongTo(Scenario.HouseholdMemberMappings["sam"]);
        await context.SaveChangesAsync(CancellationToken);
    }

    [Test]
    public async Task GetBillsAsync_IncludingHousehold_HasEveryBillInView()
    {
        // Act
        List<Bill> bills = await BuildBills().GetBillsAsync(CancellationToken).ToListAsync(CancellationToken);

        // Assert
        await Assert.That(bills.All(static x => x.IsInView)).IsTrue();
    }

    [Test]
    public async Task GetBillsAsync_JustMe_StillListsSamsButOutOfView()
    {
        // Arrange
        await ChooseJustMeAsync();

        // Act
        List<Bill> bills = await BuildBills().GetBillsAsync(CancellationToken).ToListAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(bills.Count).IsEqualTo(3);

            await Assert.That(bills.Where(static x => !x.IsInView).Select(static x => x.Name))
                .IsEquivalentTo(["Sam's phone"]);
        }
    }

    [Test]
    public async Task GetMonthAsync_JustMe_LeavesOutSamsBill()
    {
        // Arrange
        await ChooseJustMeAsync();

        // Act
        BillMonthOverview month = await BuildBills().GetMonthAsync(Now.Year, Now.Month, CancellationToken);

        // Assert
        await Assert.That(month.Bills.Select(static x => x.Bill.Name)).IsEquivalentTo(["Broadband", "My phone"]);
    }

    [Test]
    [Arguments(false, 3)]
    [Arguments(true, 2)]
    public async Task TransactionsInView_JustMe_LeavesOutSams(bool justMe, int expected)
    {
        // Arrange
        if (justMe)
        {
            await ChooseJustMeAsync();
        }

        // Act
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        AccountsInView view = await new AccountScope(CurrentUserFor(Username)).ResolveAsync(context, CancellationToken);

        List<Guid> ids = await context.BankTransactions.InView(view).Select(static x => x.Id)
            .ToListAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(ids.Count).IsEqualTo(expected);
            await Assert.That(ids.Contains(Scenario.TransactionMappings["my-spend"])).IsTrue();
        }
    }

    [Test]
    public async Task Transactions_SayWhoTheyBelongTo_TheUserAsYou()
    {
        // Act
        TransactionsService service = new(CurrentUserFor(Username), DbContextFactory,
            NullLogger<TransactionsService>.Instance, new FixedTimeProvider(Now),
            new AccountScope(CurrentUserFor(Username)));

        List<Transaction> transactions = await service.GetAllTransactionsAsync(new FilterTransactions(),
            CancellationToken).ToListAsync(CancellationToken);

        Dictionary<Guid, string?> names =
            transactions.ToDictionary(static x => x.TransactionId, static x => x.BelongsToName);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(names[Scenario.TransactionMappings["my-spend"]]).IsEqualTo("You");
            await Assert.That(names[Scenario.TransactionMappings["sams-spend"]]).IsEqualTo("Sam Example");
            await Assert.That(names[Scenario.TransactionMappings["household-spend"]]).IsNull();
        }
    }

    [Test]
    public async Task AddBillAsync_SomeoneElsesHouseholdMember_IsNotFound()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser("other"))
            .Do(s => s.HouseholdMemberScenario.WithHouseholdMember("theirs", "other"));

        SaveBill bill = new()
        {
            Name = "Gym", Payee = "GYM", AccountId = Scenario.AccountMappings["current"], ExpectedAmount = 30m,
            NextDue = DateOnly.FromDateTime(Now),
            BelongsToHouseholdMemberId = Scenario.HouseholdMemberMappings["theirs"]
        };

        // Act and assert
        await Assert.That(() => BuildBills().AddBillAsync(bill, CancellationToken)).Throws<NotFoundException>();
    }

    [Test]
    public async Task DeleteHouseholdMemberAsync_WhatWasTheirs_IsTheHouseholdsAgain()
    {
        // Arrange
        Guid samId = Scenario.HouseholdMemberMappings["sam"];

        HouseholdMemberService service = new(CurrentUserFor(Username), DbContextFactory,
            NullLogger<HouseholdMemberService>.Instance, Substitute.For<ITransferMatchingService>(),
            new AccountScope(CurrentUserFor(Username)));

        // Act
        await service.DeleteHouseholdMemberAsync(samId, CancellationToken);

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        DomainBill bill = await context.Bills.SingleAsync(x => x.Id == Scenario.BillMappings["sams"],
            CancellationToken);

        BankTransaction spend = await context.BankTransactions
            .SingleAsync(x => x.Id == Scenario.TransactionMappings["sams-spend"], CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(bill.BelongsToHouseholdMemberId).IsNull();
            await Assert.That(spend.BelongsToHouseholdMemberId).IsNull();
            await Assert.That(spend.BelongingSetByUser).IsFalse();
        }
    }

    private static DomainBill Bill(Guid userId, Guid accountId, string name, Guid? belongsTo)
    {
        DomainBill bill = new(userId, accountId, name, name, DomainBillFrequency.Monthly, 30m,
            DateOnly.FromDateTime(Now), DomainBillSource.Manual);

        bill.BelongTo(belongsTo);

        return bill;
    }

    private async Task ChooseJustMeAsync()
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        SharingSettings settings = new(Scenario.UserMappings[Username]);
        settings.ShowShared(false);
        context.SharingSettings.Add(settings);
        await context.SaveChangesAsync(CancellationToken);
    }

    private BillsService BuildBills()
    {
        FixedTimeProvider time = new(Now);

        return new BillsService(CurrentUserFor(Username), DbContextFactory, NullLogger<BillsService>.Instance,
            new BillSyncService(CurrentUserFor(Username), DbContextFactory, NullLogger<BillSyncService>.Instance,
                time, TestMetrics.Unobserved), time, new AccountScope(CurrentUserFor(Username)));
    }
}
