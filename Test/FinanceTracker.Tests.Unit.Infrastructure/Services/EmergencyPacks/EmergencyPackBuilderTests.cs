using FinanceTracker.Domain.Assets;
using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.Debts;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.Renewals;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.EmergencyPacks;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.EmergencyPacks;

/// <summary>
/// What goes in a user's pack. Where each thing is and how to find it, never a full account number or anyone
/// else's things.
/// </summary>
public class EmergencyPackBuilderTests : InfrastructureTestBase
{
    private const string Alex = "alex";
    private const string Sam = "sam";
    private static readonly DateOnly Today = new(2026, 12, 21);

    [Before(Test)]
    public async Task SeedAsync()
    {
        await Scenario.Do(s => s.UserScenario.WithUser("Alex", "Smith", "alex@example.test", Alex))
            .Do(s => s.UserScenario.WithUser("Sam", "Taylor", "sam@example.test", Sam))
            .Do(s => s.BankConnectionScenario.WithConnection("Example Bank", Alex))
            .Do(s => s.BankAccountScenario.WithAccount("alex-current", "Example Bank"));

        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        Guid alexId = Scenario.UserMappings[Alex];
        Guid samId = Scenario.UserMappings[Sam];
        Guid accountId = Scenario.AccountMappings["alex-current"];

        BankAccount account = await context.BankAccounts.SingleAsync(x => x.Id == accountId, CancellationToken);
        account.UpdateIdentifier(AccountIdentifier.Create("123456", "12345678", null));

        Renewal insurance = new(alexId, "Car insurance", RenewalKind.Insurance, Today.AddDays(20));
        insurance.Describe("Example Insurer", "POL-0000", null);

        context.Renewals.AddRange(insurance, new Renewal(samId, "Sam's passport", RenewalKind.Passport, Today));
        context.Assets.Add(new Asset(alexId, "Workplace pension", AssetKind.Pension, 1000m, Today, null));
        context.Assets.Add(new Asset(samId, "Sam's car", AssetKind.Vehicle, 1000m, Today, null));
        context.Debts.Add(new Debt(alexId, "Car loan", "Example Lender", 8000m, Today, 6.9m, 250m));

        context.Bills.Add(new Bill(alexId, accountId, "Broadband", "EXAMPLE BROADBAND", BillFrequency.Monthly, 30m,
            Today.AddDays(5), BillSource.Manual));

        await context.SaveChangesAsync(CancellationToken);
    }

    [Test]
    public async Task BuildAsync_ListsWhereEachIs_WithOnlyTheLastDigits_AndNothingOfAnyoneElses()
    {
        // Arrange
        string bank = await BankNameAsync();

        // Act
        EmergencyPackContent pack = await Builder(Alex).BuildAsync(Today, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(pack.Owner).IsEqualTo("Alex Smith");
            await Assert.That(pack.Accounts.Single().With).IsEqualTo(bank);
            await Assert.That(pack.Accounts.Single().Details).IsEqualTo("Ending 5678");

            await Assert.That(pack.Assets.Select(static x => (x.Name, x.With)))
                .IsEquivalentTo([("Workplace pension", (string?)"Pension")]);

            await Assert.That(pack.Renewals.Single().With).IsEqualTo("Insurance · Example Insurer");
            await Assert.That(pack.Renewals.Single().Details).StartsWith("POL-0000 · Due ");
            await Assert.That(pack.Debts.Single().With).IsEqualTo("Example Lender");
            await Assert.That(pack.Bills.Single().With).IsEqualTo("EXAMPLE BROADBAND");
            await Assert.That(pack.Bills.Single().Details).EndsWith(" monthly");

            await Assert.That(pack.Accounts.Concat(pack.Assets).Concat(pack.Renewals).All(static x => x.Whose is null))
                .IsTrue();

            await Assert.That(pack.Contacts).IsEmpty();
        }
    }

    private async Task<string> BankNameAsync()
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        return await context.BankConnections.Select(static x => x.Name).SingleAsync(CancellationToken);
    }

    private EmergencyPackBuilder Builder(string username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<EmergencyPackBuilder>.Instance,
            new AccountScope(CurrentUserFor(username)));
}
