using System.Text.Json;
using FinanceTracker.Contracts.MoneyOwed;
using FinanceTracker.Contracts.Services;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Ai;

public class MoneyOwedToolsTests : AiToolTestBase
{
    private readonly IMoneyOwedService _moneyOwedService = Substitute.For<IMoneyOwedService>();

    public MoneyOwedToolsTests()
    {
        Services.AddSingleton(_moneyOwedService);

        _moneyOwedService.GetOwedAsync(Arg.Any<CancellationToken>()).Returns(new[]
        {
            Owed("CONCERT TICKETS", 30m, from: "A friend", isLate: true),
            Owed("TRAIN FARE", 12m, from: null, isLate: false),
            Owed("RETURNED JACKET", 45m, from: "Example Shop", isLate: false, backOn: new DateOnly(2026, 6, 1))
        }.ToAsyncEnumerable());
    }

    [Test]
    public async Task GetMoneyOwed_GivesWhatsStillToCome_WithTheTotalAndHowManyAreLate()
    {
        // Act
        JsonElement owed = await CallAsync("get_money_owed");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(owed.GetProperty("stillToCome").GetDecimal()).IsEqualTo(42m);
            await Assert.That(owed.GetProperty("late").GetInt32()).IsEqualTo(1);

            await Assert.That(owed.GetProperty("owed").EnumerateArray()
                    .Select(static x => x.GetProperty("payment").GetString()!))
                .IsEquivalentTo(["CONCERT TICKETS", "TRAIN FARE"]);

            await Assert.That(owed.GetProperty("link").GetString()).IsEqualTo("/Owed");
        }
    }

    [Test]
    public async Task GetMoneyOwed_WithWhatCameBack_GivesThatToo()
    {
        // Act
        JsonElement owed = await CallAsync("get_money_owed", new { includeBack = true });

        // Assert
        JsonElement back = owed.GetProperty("owed")[2];

        using (Assert.Multiple())
        {
            await Assert.That(back.GetProperty("backOn").GetString()).IsEqualTo("2026-06-01");
            await Assert.That(owed.GetProperty("stillToCome").GetDecimal()).IsEqualTo(42m);
        }
    }

    private static OwedMoney Owed(string description, decimal amount, string? from, bool isLate,
        DateOnly? backOn = null) => new()
    {
        Id = Guid.NewGuid(),
        TransactionId = Guid.NewGuid(),
        Description = description,
        PaidOn = new DateOnly(2026, 5, 20),
        Paid = amount,
        Amount = amount,
        From = from,
        DueOn = new DateOnly(2026, 6, 3),
        BackOn = backOn,
        IsLate = isLate
    };
}
