using System.Globalization;
using System.Text.Json;
using FinanceTracker.Contracts.Renewals;
using FinanceTracker.Contracts.Services;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Ai;

public class RenewalToolsTests : AiToolTestBase
{
    private readonly IRenewalsService _renewalsService = Substitute.For<IRenewalsService>();

    public RenewalToolsTests() => Services.AddSingleton(_renewalsService);

    [Test]
    public async Task ListsEachSoonestFirst_WithoutItsReference()
    {
        // Arrange
        DateOnly today = DateOnly.FromDateTime(Now);

        _renewalsService.GetRenewalsAsync(Arg.Any<CancellationToken>()).Returns(
        [
            new Renewal
            {
                Name = "Passport", Kind = RenewalKind.Passport, RenewsOn = today.AddYears(4), RenewEveryMonths = 120
            },
            new Renewal
            {
                Name = "Car insurance",
                Kind = RenewalKind.Insurance,
                Provider = "Example Insurer",
                Reference = "POL-0000",
                RenewsOn = today.AddDays(20),
                RenewEveryMonths = 12,
                BillName = "Car insurance",
                DocumentCount = 1,
                History = [new PastRenewal { Due = today.AddDays(-345), RenewedOn = today.AddDays(-350) }]
            }
        ]);

        // Act
        JsonElement result = await CallAsync("get_renewals");

        // Assert
        JsonElement first = result.GetProperty("renewals")[0];

        using (Assert.Multiple())
        {
            await Assert.That(first.GetProperty("name").GetString()).IsEqualTo("Car insurance");
            await Assert.That(first.GetProperty("daysLeft").GetInt32()).IsEqualTo(20);
            await Assert.That(first.GetProperty("provider").GetString()).IsEqualTo("Example Insurer");

            await Assert.That(first.GetProperty("lastRenewed").GetString())
                .IsEqualTo(today.AddDays(-350).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

            await Assert.That(result.GetRawText()).DoesNotContain("POL-0000");
            await Assert.That(result.GetProperty("renewals")[1].GetProperty("name").GetString()).IsEqualTo("Passport");
            await Assert.That(result.GetProperty("link").GetString()).EndsWith("/Renewals");
        }
    }
}
