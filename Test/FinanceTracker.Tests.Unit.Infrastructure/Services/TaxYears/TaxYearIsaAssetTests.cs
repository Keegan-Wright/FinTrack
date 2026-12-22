using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Assets;
using FinanceTracker.Contracts.TaxYears;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Infrastructure.Assets;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Infrastructure.TaxYears;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.Extensions.Logging.Abstractions;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.TaxYears;

/// <summary>
/// A user with a stocks and shares ISA kept as an asset, in the 2026 to 2027 tax year. £2,000 left their current
/// account for it, linked to it.
/// </summary>
public class TaxYearIsaAssetTests : InfrastructureTestBase
{
    private const string Username = "primary";
    private const string OtherUsername = "secondary";

    private static readonly DateTime Now = new(2026, 11, 2, 12, 0, 0, DateTimeKind.Utc);

    private Guid _sharesId;

    [Before(Test)]
    public async Task SeedAsync()
    {
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank", static (userId, connectionId) =>
                new BankAccount(userId, connectionId, "main-1", "TRANSACTION", "Current", "GBP")))
            .Do(s => s.TransactionScenario.WithTransaction("to-shares", "main",
                new TransactionDetails(Guid.NewGuid().ToString(), "INVESTING CO", TransactionType.Debit, "DEBIT",
                    -2_000m, "GBP", new DateTime(2026, 5, 1, 12, 0, 0, DateTimeKind.Utc), false, [],
                    TransactionMetadata.None, false)));

        Asset shares = await Assets(Username).AddAssetAsync(Asset("Stocks ISA", AssetKind.Investments, isa: true),
            CancellationToken);

        _sharesId = shares.Id;

        await Assets(Username).PayIntoAssetAsync(Scenario.TransactionMappings["to-shares"],
            new PayIntoAsset { AssetId = _sharesId }, CancellationToken);
    }

    [Test]
    public async Task GetTaxYearAsync_LinkedPayment_CountsAgainstTheAllowance()
    {
        // Act
        TaxYearSummary year = await TaxYears(Username).GetTaxYearAsync(null, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(year.IsaPaidIn).IsEqualTo(2_000m);
            await Assert.That(year.IsaAssets.Single().Name).IsEqualTo("Stocks ISA");
            await Assert.That(year.IsaAssets.Single().Amount).IsEqualTo(2_000m);
            await Assert.That(year.IsaAssets.Single().PaidElsewhere).IsEqualTo(0m);
        }
    }

    [Test]
    public async Task ChangeIsaPaidElsewhereAsync_AddsToWhatWasLinked_ForThatYearOnly()
    {
        // Act
        TaxYearSummary year = await TaxYears(Username).ChangeIsaPaidElsewhereAsync(_sharesId,
            new ChangeIsaPaidElsewhere { Amount = 1_500m }, null, CancellationToken);

        TaxYearSummary before = await TaxYears(Username).GetTaxYearAsync(2025, CancellationToken);
        Asset shares = await Assets(Username).GetAssetAsync(_sharesId, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(year.IsaPaidIn).IsEqualTo(3_500m);
            await Assert.That(year.IsaAssets.Single().PaidElsewhere).IsEqualTo(1_500m);
            await Assert.That(before.IsaPaidIn).IsEqualTo(0m);
            await Assert.That(shares.IsaPaidElsewhere.Single().StartYear).IsEqualTo(2026);
            await Assert.That(shares.IsaPaidElsewhere.Single().Amount).IsEqualTo(1_500m);
        }
    }

    [Test]
    public async Task GetTaxYearAsync_AssetNoLongerAnIsa_IsLeftOut()
    {
        // Arrange
        await Assets(Username).UpdateAssetAsync(_sharesId,
            new SaveAsset { Name = "Stocks ISA", Kind = AssetKind.Investments, IsIsa = false }, CancellationToken);

        // Act
        TaxYearSummary year = await TaxYears(Username).GetTaxYearAsync(null, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(year.IsaPaidIn).IsEqualTo(0m);
            await Assert.That(year.IsaAssets).IsEmpty();
        }
    }

    [Test]
    public async Task ChangeIsaPaidElsewhereAsync_NotAnIsa_IsRefused()
    {
        // Arrange
        Asset pension = await Assets(Username).AddAssetAsync(Asset("Pension", AssetKind.Pension, isa: false),
            CancellationToken);

        // Act, Assert
        await Assert.That(() => TaxYears(Username).ChangeIsaPaidElsewhereAsync(pension.Id,
            new ChangeIsaPaidElsewhere { Amount = 100m }, null, CancellationToken)).Throws<DomainRuleException>();
    }

    [Test]
    public async Task ChangeIsaPaidElsewhereAsync_SomeoneElsesIsa_IsNotFound() =>
        await Assert.That(() => TaxYears(OtherUsername).ChangeIsaPaidElsewhereAsync(_sharesId,
            new ChangeIsaPaidElsewhere { Amount = 100m }, null, CancellationToken)).Throws<NotFoundException>();

    [Test]
    public async Task AddAssetAsync_APensionAsAnIsa_IsRefused() =>
        await Assert.That(() => Assets(Username).AddAssetAsync(Asset("Pension", AssetKind.Pension, isa: true),
            CancellationToken)).Throws<DomainRuleException>();

    private static NewAsset Asset(string name, AssetKind kind, bool isa) => new()
    {
        Name = name,
        Kind = kind,
        Value = 10_000m,
        ValuedOn = new DateOnly(2026, 1, 1),
        RemindEveryMonths = null,
        IsIsa = isa
    };

    private AssetsService Assets(string username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<AssetsService>.Instance,
            new FixedTimeProvider(Now), new AccountScope(CurrentUserFor(username)));

    private TaxYearService TaxYears(string username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<TaxYearService>.Instance,
            new FixedTimeProvider(Now), new AccountScope(CurrentUserFor(username)));
}
