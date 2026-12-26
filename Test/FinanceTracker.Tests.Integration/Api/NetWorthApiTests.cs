using System.Text;
using FinanceTracker.Contracts.Assets;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Balances;
using FinanceTracker.Infrastructure;
using FinanceTracker.Tests.Integration.Http;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using DomainNetWorthSnapshot = FinanceTracker.Domain.NetWorth.NetWorthSnapshot;

namespace FinanceTracker.Tests.Integration.Api;

public class NetWorthApiTests : IntegrationTestBase
{
    [Test]
    public async Task GetNetWorth_FromADay_ListsOnlyTheDaysFromIt()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();

        await Scenario.Do(s => s.BankConnectionScenario.WithConnection("bank", user.Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"));

        await AddBalanceAsync(user, new DateOnly(2026, 1, 10), 100m, BalanceSnapshotSource.Derived);
        await AddBalanceAsync(user, new DateOnly(2026, 2, 10), 200m, BalanceSnapshotSource.Synced);
        INetWorthService service = ApiFor(user).Get<INetWorthService>();

        // Act
        NetWorthHistory history = await service.GetNetWorthAsync(new DateOnly(2026, 2, 1), CancellationToken);

        List<AccountBalanceHistory> balances = await service.GetBalanceHistoriesAsync(null, CancellationToken)
            .ToListAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(history.Points.Select(static x => x.NetWorth)).IsEquivalentTo([200m]);
            await Assert.That(history.Breakdown.Single().Amount).IsEqualTo(200m);

            await Assert.That(balances.Single().Points.Select(static x => x.IsDerived)).IsEquivalentTo(
                [true, false], TUnit.Assertions.Enums.CollectionOrdering.Matching);
        }
    }

    [Test]
    public async Task Projection_Saved_IsKeptAndTakesAWhatIf()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();

        await Scenario.Do(s => s.BankConnectionScenario.WithConnection("bank", user.Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"));

        await AddBalanceAsync(user, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1), 1000m,
            BalanceSnapshotSource.Synced);

        INetWorthService service = ApiFor(user).Get<INetWorthService>();
        DateOnly bornIn = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-30);
        ProjectionSettings settings = new()
        {
            BornIn = bornIn,
            TargetAge = 40,
            Inflation = 3,
            GrowthRates = [new ProjectionGrowthRate { Kind = AssetKind.Pension, Rate = 6, Swing = 12 }],
            MonthlySaving = 200m,
            AddFreedPayments = false,
            AddedRises = false,
            Goal = new ProjectionGoal { Amount = 5_000m, Age = 38, LeavesHomeOut = true },
            Withdrawals =
            [
                new ProjectionWithdrawal
                {
                    Name = "Deposit", Amount = 500m, Age = 35, TakenFrom = AssetKind.Investments, IsKeptAsCash = true
                }
            ]
        };

        // Act
        await service.SaveProjectionSettingsAsync(settings, CancellationToken);

        NetWorthProjection projection = await service.GetProjectionAsync(
            new ProjectionWhatIf { ExtraMonthlySaving = 100m, YearsLater = 5 }, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(projection.Settings.BornIn).IsEqualTo(new DateOnly(bornIn.Year, bornIn.Month, 1));
            await Assert.That(projection.Settings.Inflation).IsEqualTo(3m);

            await Assert.That(projection.Settings.GrowthRates.Single(static x => x.Kind == AssetKind.Pension).Rate)
                .IsEqualTo(6m);

            await Assert.That(projection.Settings.GrowthRates.Single(static x => x.Kind == AssetKind.Pension).Swing)
                .IsEqualTo(12m);

            await Assert.That(projection.Settings.Goal!.Amount).IsEqualTo(5_000m);
            await Assert.That(projection.Settings.Goal.LeavesHomeOut).IsTrue();
            await Assert.That(projection.GoalInTen).IsEqualTo(10);
            await Assert.That(projection.Settings.Withdrawals.Single().Name).IsEqualTo("Deposit");
            await Assert.That(projection.Settings.Withdrawals.Single().TakenFrom).IsEqualTo(AssetKind.Investments);
            await Assert.That(projection.Settings.AddFreedPayments).IsFalse();
            await Assert.That(projection.Settings.AddedRises).IsFalse();
            await Assert.That(projection.Breakdown!.End).IsEqualTo(projection.Points[^1].Middle);
            await Assert.That(projection.TargetAge).IsEqualTo(45);
            await Assert.That(projection.MonthlySaving).IsEqualTo(300m);
            await Assert.That(projection.Points[0].Middle).IsEqualTo(1000m);
            await Assert.That(projection.Points[^1].Age).IsEqualTo(45);
        }
    }

    [Test]
    public async Task Projection_TargetAgeOutOfRange_IsRefused()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        INetWorthService service = ApiFor(user).Get<INetWorthService>();

        // Act & Assert
        await Assert.That(() => service.SaveProjectionSettingsAsync(new ProjectionSettings { TargetAge = 12 },
            CancellationToken)).Throws<HttpRequestException>();
    }

    [Test]
    public async Task ProjectionPdf_WithAWhatIf_IsAPdf()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        IExportsService exports = ApiFor(user).Get<IExportsService>();
        using MemoryStream pdf = new();

        // Act
        await exports.WriteProjectionAsync(new ProjectionWhatIf { ExtraMonthlySaving = 100m, YearsLater = 2 }, pdf,
            CancellationToken);

        // Assert
        await Assert.That(Encoding.ASCII.GetString(pdf.ToArray(), 0, 5)).IsEqualTo("%PDF-");
    }

    [Test]
    public async Task NetWorthPdf_ForARange_IsAPdf()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        IExportsService exports = ApiFor(user).Get<IExportsService>();
        using MemoryStream pdf = new();

        // Act
        await exports.WriteNetWorthAsync(new DateOnly(2026, 6, 21), pdf, CancellationToken);

        // Assert
        await Assert.That(Encoding.ASCII.GetString(pdf.ToArray(), 0, 5)).IsEqualTo("%PDF-");
    }

    [Test]
    public async Task ProjectionPdf_WhatIfTooFar_IsRefused()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        IExportsService exports = ApiFor(user).Get<IExportsService>();
        using MemoryStream pdf = new();

        // Act & Assert
        await Assert.That(() => exports.WriteProjectionAsync(new ProjectionWhatIf { YearsLater = 31 }, pdf,
            CancellationToken)).Throws<HttpRequestException>();
    }

    private async Task AddBalanceAsync(SignedInUser user, DateOnly day, decimal current,
        BalanceSnapshotSource source)
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        Guid userId = Scenario.UserMappings[user.Username];

        BalanceSnapshot balance = new(userId, Scenario.AccountMappings["main"], day,
            new AccountBalance(current, current, day.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc)), source,
            isStale: false);

        context.BalanceSnapshots.Add(balance);
        context.NetWorthSnapshots.Add(new DomainNetWorthSnapshot(userId, day, [balance]));
        await context.SaveChangesAsync(CancellationToken);
    }
}
