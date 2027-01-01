using FinanceTracker.Contracts.PaydayAllocations;
using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Domain.Debts;
using FinanceTracker.Domain.PaydayAllocations;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Bills;
using FinanceTracker.Infrastructure.Budgets;
using FinanceTracker.Infrastructure.Debts;
using FinanceTracker.Infrastructure.PaydayAllocations;
using FinanceTracker.Infrastructure.SavingsGoals;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Infrastructure.YearlyCosts;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using AllocationBasis = FinanceTracker.Contracts.PaydayAllocations.AllocationBasis;
using AllocationLineKind = FinanceTracker.Contracts.PaydayAllocations.AllocationLineKind;
using DomainHouseholdMember = FinanceTracker.Domain.Household.HouseholdMember;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.PaydayAllocations;

/// <summary>
/// A payday allocation is the same whether the user chose Just me or Including household. Its lines are for a budget,
/// a debt and bills that belong to Sam, who lives with them, worked out by the services themselves.
/// </summary>
public class PaydayAllocationViewTests : InfrastructureTestBase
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
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.BudgetScenario.WithBudget("sams", Username, userId =>
            {
                Budget budget = new(userId, "Sam's fun", [Guid.NewGuid()], [], 200m,
                    BudgetMonth.Of(DateOnly.FromDateTime(Now)), RolloverMode.None);

                budget.BelongTo(Scenario.HouseholdMemberMappings["sam"]);

                return budget;
            }))
            .Do(s => s.DebtScenario.WithDebt("sams", Username, userId =>
            {
                Debt debt = new(userId, "Sam's loan", null, 900m, new DateOnly(2026, 12, 1), 0m, 100m);
                debt.BelongTo(Scenario.HouseholdMemberMappings["sam"]);

                return debt;
            }))
            .Do(s => s.BillScenario.WithBill("household", Username, "main", static (userId, accountId) =>
                new Bill(userId, accountId, "Broadband", "BROADBAND", BillFrequency.Monthly, 40m,
                    new DateOnly(2026, 12, 20), BillSource.Manual)))
            .Do(s => s.BillScenario.WithBill("sams-phone", Username, "main", (userId, accountId) =>
                SamsBill(userId, accountId, "Sam's phone", BillFrequency.Monthly, 60m, new DateOnly(2026, 12, 21))))
            .Do(s => s.BillScenario.WithBill("sams-insurance", Username, "main", (userId, accountId) =>
                SamsBill(userId, accountId, "Sam's insurance", BillFrequency.Yearly, 600m,
                    new DateOnly(2027, 3, 21))));

        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        DebtPayoffSettings plan = new(Scenario.UserMappings[Username]);
        plan.Change(PayoffStrategy.Avalanche, extra: 150m, includeMortgages: false);
        context.DebtPayoffSettings.Add(plan);
        await context.SaveChangesAsync(CancellationToken);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task GetAllocationAsync_WhicheverViewTheyChose_AsksForWhatBelongsToSomeoneElseToo(bool justMe)
    {
        // Arrange
        await SaveAllocationAsync();

        if (justMe)
        {
            await ChooseJustMeAsync();
        }

        // Act
        YourPaydayAllocation allocation = await BuildSubject().GetAllocationAsync(CancellationToken);

        // Assert, the debt's own 100 and the plan's extra 150, and 40 and 60 of bills
        List<AllocatedPaydayLine> lines = allocation.Payday!.Lines;

        using (Assert.Multiple())
        {
            await Assert.That(lines.Any(static x => x.IsMissing)).IsFalse();
            await Assert.That(Asked(lines, AllocationLineKind.Budget)).IsEqualTo(200m);
            await Assert.That(Asked(lines, AllocationLineKind.Debt)).IsEqualTo(250m);
            await Assert.That(Asked(lines, AllocationLineKind.Bills)).IsEqualTo(100m);
            await Assert.That(Asked(lines, AllocationLineKind.YearlyCosts)).IsGreaterThan(0m);
        }
    }

    [Test]
    public async Task RefreshAsync_OnJustMe_KeepsThePaydaysRecordAsItWas()
    {
        // Arrange
        await SaveAllocationAsync();
        List<decimal> before = await RecordedAsync();
        await ChooseJustMeAsync();

        // Act
        await BuildSync().RefreshAsync(CancellationToken);

        // Assert
        await Assert.That(await RecordedAsync())
            .IsEquivalentTo(before, TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    private static decimal Asked(List<AllocatedPaydayLine> lines, AllocationLineKind kind) =>
        lines.Single(x => x.Kind == kind).Asked;

    private Bill SamsBill(Guid userId, Guid accountId, string name, BillFrequency frequency, decimal amount,
        DateOnly startsOn)
    {
        Bill bill = new(userId, accountId, name, name.ToUpperInvariant(), frequency, amount, startsOn,
            BillSource.Manual);

        bill.BelongTo(Scenario.HouseholdMemberMappings["sam"]);

        return bill;
    }

    private Task<YourPaydayAllocation> SaveAllocationAsync() =>
        BuildSubject().SaveAllocationAsync(new SavePaydayAllocation
        {
            AccountId = Scenario.AccountMappings["main"],
            Basis = AllocationBasis.FixedAmount,
            FixedAmount = 2_000m,
            Lines =
            [
                new PaydayAllocationLine { Kind = AllocationLineKind.Bills },
                new PaydayAllocationLine
                {
                    Kind = AllocationLineKind.Budget, TargetId = Scenario.BudgetMappings["sams"]
                },
                new PaydayAllocationLine { Kind = AllocationLineKind.Debt, TargetId = Scenario.DebtMappings["sams"] },
                new PaydayAllocationLine { Kind = AllocationLineKind.YearlyCosts },
                new PaydayAllocationLine { Kind = AllocationLineKind.Remainder }
            ]
        }, CancellationToken);

    /// <summary>
    /// What each line gets on the payday's saved record.
    /// </summary>
    private async Task<List<decimal>> RecordedAsync()
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        PaydayAllocationMonth month = await context.PaydayAllocationMonths.AsNoTracking().SingleAsync(CancellationToken);

        return [.. month.Lines.Select(static x => x.Given)];
    }

    private async Task ChooseJustMeAsync()
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        SharingSettings settings = new(Scenario.UserMappings[Username]);
        settings.ShowShared(false);
        context.SharingSettings.Add(settings);
        await context.SaveChangesAsync(CancellationToken);
    }

    private PaydayAllocationService BuildSubject() =>
        new(CurrentUserFor(Username), DbContextFactory, NullLogger<PaydayAllocationService>.Instance,
            new FixedTimeProvider(Now), new AccountScope(CurrentUserFor(Username)), BuildBudgets(), BuildGoals(),
            BuildDebts(), BuildBills(), BuildYearlyCosts());

    private PaydayAllocationSyncService BuildSync() =>
        new(CurrentUserFor(Username), DbContextFactory, NullLogger<PaydayAllocationSyncService>.Instance,
            new FixedTimeProvider(Now), new AccountScope(CurrentUserFor(Username)), BuildBudgets(), BuildGoals(),
            BuildDebts(), BuildBills(), BuildYearlyCosts());

    private BudgetsService BuildBudgets() =>
        new(CurrentUserFor(Username), DbContextFactory, NullLogger<BudgetsService>.Instance,
            new FixedTimeProvider(Now), BuildGoals(), ResultCache);

    private SavingsGoalsService BuildGoals() =>
        new(CurrentUserFor(Username), DbContextFactory,
            NullLogger<SavingsGoalsService>.Instance, new FixedTimeProvider(Now));

    private DebtsService BuildDebts() =>
        new(CurrentUserFor(Username), DbContextFactory, NullLogger<DebtsService>.Instance,
            new FixedTimeProvider(Now), new AccountScope(CurrentUserFor(Username)));

    private BillsService BuildBills()
    {
        FixedTimeProvider time = new(Now);

        return new BillsService(CurrentUserFor(Username), DbContextFactory, NullLogger<BillsService>.Instance,
            new BillSyncService(CurrentUserFor(Username), DbContextFactory, NullLogger<BillSyncService>.Instance,
                time, TestMetrics.Unobserved), time, new AccountScope(CurrentUserFor(Username)));
    }

    private YearlyCostsService BuildYearlyCosts() =>
        new(CurrentUserFor(Username), DbContextFactory, NullLogger<YearlyCostsService>.Instance,
            new FixedTimeProvider(Now), new AccountScope(CurrentUserFor(Username)), BuildGoals());
}
