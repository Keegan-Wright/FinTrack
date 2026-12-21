using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Assets;
using FinanceTracker.Contracts.Debts;
using FinanceTracker.Domain.Common;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Assets;
using FinanceTracker.Infrastructure.Debts;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Debt = FinanceTracker.Contracts.Debts.Debt;
using DomainDebt = FinanceTracker.Domain.Debts.Debt;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Debts;

/// <summary>
/// A user's home worth £250,000, and a mortgage on it of £191,000 with no interest, paid at £1,000 a month.
/// </summary>
public class DebtMortgageTests : InfrastructureTestBase
{
    private const string Username = "primary";
    private const string OtherUsername = "secondary";

    private static readonly DateTime Now = new(2026, 11, 2, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly DealEnds = new(2027, 3, 1);

    private Guid _homeId;

    [Before(Test)]
    public async Task SeedAsync()
    {
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.UserScenario.WithUser(OtherUsername));

        Asset home = await Assets(Username).AddAssetAsync(Home(), CancellationToken);
        _homeId = home.Id;
    }

    [Test]
    public async Task AddDebtAsync_AMortgageOnTheirHome_SaysItsLoanToValueAndDealEnd()
    {
        // Act
        Debt added = await Debts(Username).AddDebtAsync(Mortgage(_homeId), CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(added.IsMortgage).IsTrue();
            await Assert.That(added.DealEndsOn).IsEqualTo(DealEnds);
            await Assert.That(added.PropertyName).IsEqualTo("Home");
            await Assert.That(added.LoanToValue!.Percent).IsEqualTo(76.4m);
            await Assert.That(added.LoanToValue.PropertyValue).IsEqualTo(250_000m);
            await Assert.That(added.LoanToValue.NextBand).IsEqualTo(75);
            await Assert.That(added.LoanToValue.ToNextBand).IsEqualTo(3_500m);
        }
    }

    [Test]
    public async Task UpdateDebtAsync_NoLongerAMortgage_ForgetsItsDealEndAndProperty()
    {
        // Arrange
        Debt added = await Debts(Username).AddDebtAsync(Mortgage(_homeId), CancellationToken);
        SaveDebt loan = Mortgage(null);
        loan.IsMortgage = false;
        loan.DealEndsOn = null;

        // Act
        Debt updated = await Debts(Username).UpdateDebtAsync(added.Id, loan, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(updated.IsMortgage).IsFalse();
            await Assert.That(updated.DealEndsOn).IsNull();
            await Assert.That(updated.PropertyId).IsNull();
            await Assert.That(updated.LoanToValue).IsNull();
        }
    }

    [Test]
    public async Task AddDebtAsync_OnAPropertyTheyDontSee_IsNotFound()
    {
        // Arrange
        Asset theirs = await Assets(OtherUsername).AddAssetAsync(Home(), CancellationToken);

        // Act & Assert
        await Assert.That(() => Debts(Username).AddDebtAsync(Mortgage(theirs.Id), CancellationToken))
            .Throws<NotFoundException>();
    }

    [Test]
    public async Task AddDebtAsync_OnAnAssetThatIsntAProperty_BreaksTheRule()
    {
        // Arrange
        NewAsset pension = Home();
        pension.Name = "Pension";
        pension.Kind = AssetKind.Pension;
        Asset added = await Assets(Username).AddAssetAsync(pension, CancellationToken);

        // Act & Assert
        await Assert.That(() => Debts(Username).AddDebtAsync(Mortgage(added.Id), CancellationToken))
            .Throws<DomainRuleException>();
    }

    [Test]
    public async Task DeleteAssetAsync_ItsMortgage_StaysAMortgageOnNoPropertyAndStillLoads()
    {
        // Arrange
        Debt added = await Debts(Username).AddDebtAsync(Mortgage(_homeId), CancellationToken);

        // Act
        await Assets(Username).DeleteAssetAsync(_homeId, CancellationToken);
        DebtDetail detail = await Debts(Username).GetDebtAsync(added.Id, CancellationToken);

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        DomainDebt stored = await context.Debts.SingleAsync(x => x.Id == added.Id, CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(detail.Debt.IsMortgage).IsTrue();
            await Assert.That(detail.Debt.PropertyId).IsNull();
            await Assert.That(detail.Debt.LoanToValue).IsNull();
            await Assert.That(stored.PropertyId).IsNull();
        }
    }

    [Test]
    [Arguments(0, 191)]
    [Arguments(91_000, 100)]
    [Arguments(200_000, 0)]
    public async Task ForecastAsync_AOneOffPayment_PaysItOffSooner(int oneOff, int months)
    {
        // Arrange
        Debt added = await Debts(Username).AddDebtAsync(Mortgage(_homeId), CancellationToken);

        // Act
        DebtForecast forecast = await Debts(Username).ForecastAsync(added.Id, 1_000m, oneOff, CancellationToken);

        // Assert
        await Assert.That(forecast.Months).IsEqualTo(months);
    }

    [Test]
    public async Task ForecastAsync_ANegativeOneOff_Throws()
    {
        // Arrange
        Debt added = await Debts(Username).AddDebtAsync(Mortgage(_homeId), CancellationToken);

        // Act & Assert
        await Assert.That(() => Debts(Username).ForecastAsync(added.Id, 1_000m, -1m, CancellationToken))
            .Throws<ArgumentOutOfRangeException>();
    }

    private static NewAsset Home() => new()
    {
        Name = "Home",
        Kind = AssetKind.Property,
        Value = 250_000m,
        ValuedOn = new DateOnly(2026, 1, 1),
        RemindEveryMonths = null
    };

    private static SaveDebt Mortgage(Guid? propertyId) => new()
    {
        Name = "Mortgage",
        Lender = "Lender",
        StartingBalance = 191_000m,
        StartedOn = new DateOnly(2026, 11, 1),
        InterestRate = 0m,
        MonthlyPayment = 1_000m,
        IsMortgage = true,
        DealEndsOn = DealEnds,
        PropertyId = propertyId
    };

    private AssetsService Assets(string username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<AssetsService>.Instance,
            new FixedTimeProvider(Now), new AccountScope(CurrentUserFor(username)));

    private DebtsService Debts(string username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<DebtsService>.Instance, new FixedTimeProvider(Now),
            new AccountScope(CurrentUserFor(username)));
}
