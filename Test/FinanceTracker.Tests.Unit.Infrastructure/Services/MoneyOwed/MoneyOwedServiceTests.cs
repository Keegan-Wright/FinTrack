using FinanceTracker.Contracts;
using FinanceTracker.Contracts.MoneyOwed;
using FinanceTracker.Domain.Common;
using FinanceTracker.Infrastructure.MoneyOwed;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.Extensions.Logging.Abstractions;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.MoneyOwed;

public class MoneyOwedServiceTests : MoneyOwedTestBase
{
    private static readonly DateOnly PaidOn = DateOnly.FromDateTime(Paid);

    [Test]
    public async Task Expect_AllOfAPayment_IsStillToComeForTwoWeeks()
    {
        // Arrange
        await WithTransactionAsync("tickets", "CONCERT TICKETS", -60m, Paid);

        // Act
        OwedMoney saved = await BuildSubject().ExpectAsync(new ExpectMoneyBack
        {
            TransactionId = Scenario.TransactionMappings["tickets"]
        }, CancellationToken);

        // Assert
        List<OwedMoney> owed = await BuildSubject().GetOwedAsync(CancellationToken).ToListAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(owed.Select(static x => x.Id)).IsEquivalentTo([saved.Id]);
            await Assert.That(saved.Description).IsEqualTo("CONCERT TICKETS");
            await Assert.That(saved.Amount).IsEqualTo(60m);
            await Assert.That(saved.PaidOn).IsEqualTo(PaidOn);
            await Assert.That(saved.DueOn).IsEqualTo(PaidOn.AddDays(14));
            await Assert.That(saved.BackOn).IsNull();
        }
    }

    [Test]
    public async Task Expect_AlreadyCameInOnAnotherAccount_IsTickedOffStraightAway()
    {
        // Arrange
        await WithTransactionAsync("tickets", "CONCERT TICKETS", -60m, Paid);
        await WithTransactionAsync("back", "SAM SMITH", 29.50m, Paid.AddHours(6), Saver);

        // Act
        OwedMoney saved = await BuildSubject().ExpectAsync(new ExpectMoneyBack
        {
            TransactionId = Scenario.TransactionMappings["tickets"],
            Amount = 30m,
            From = "Sam",
            DueOn = PaidOn.AddDays(7)
        }, CancellationToken);

        // Assert
        OwedMoney owed = await BuildSubject().GetOwedAsync(CancellationToken).SingleAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(owed.Id).IsEqualTo(saved.Id);
            await Assert.That(owed.BackOn).IsEqualTo(PaidOn);
            await Assert.That(owed.TickedOff).IsFalse();
            await Assert.That(owed.BackTransactionId).IsEqualTo(Scenario.TransactionMappings["back"]);
            await Assert.That(owed.BackDescription).IsEqualTo("SAM SMITH");
        }
    }

    [Test]
    public async Task TickOff_MatchedToTheWrongMoneyIn_ChangesToTheOneChosen()
    {
        // Arrange
        await WithTransactionAsync("tickets", "CONCERT TICKETS", -60m, Paid);
        await WithTransactionAsync("wrong", "ALEX JONES", 30m, Paid.AddHours(2));
        await WithTransactionAsync("sam", "SAM SMITH", 30m, Paid.AddHours(6), Saver);

        OwedMoney saved = await BuildSubject().ExpectAsync(new ExpectMoneyBack
        {
            TransactionId = Scenario.TransactionMappings["tickets"],
            Amount = 30m
        }, CancellationToken);

        // Act
        await BuildSubject().TickOffAsync(saved.Id,
            new TickOffMoneyBack { TransactionId = Scenario.TransactionMappings["sam"] }, CancellationToken);

        // Assert
        OwedMoney owed = await BuildSubject().GetOwedAsync(CancellationToken).SingleAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(saved.BackDescription).IsEqualTo("ALEX JONES");
            await Assert.That(owed.BackTransactionId).IsEqualTo(Scenario.TransactionMappings["sam"]);
            await Assert.That(owed.BackDescription).IsEqualTo("SAM SMITH");
            await Assert.That(owed.TickedOff).IsFalse();
        }
    }

    [Test]
    public async Task Expect_SamePaymentAgain_ChangesIt()
    {
        // Arrange
        await WithTransactionAsync("tickets", "CONCERT TICKETS", -60m, Paid);
        Guid tickets = Scenario.TransactionMappings["tickets"];
        await BuildSubject().ExpectAsync(new ExpectMoneyBack { TransactionId = tickets }, CancellationToken);

        // Act
        await BuildSubject().ExpectAsync(new ExpectMoneyBack { TransactionId = tickets, Amount = 20m, From = "Alex" },
            CancellationToken);

        // Assert
        OwedMoney owed = await BuildSubject().GetOwedAsync(CancellationToken).SingleAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(owed.Amount).IsEqualTo(20m);
            await Assert.That(owed.From).IsEqualTo("Alex");
        }
    }

    [Test]
    public async Task Expect_MoneyIn_IsRefused()
    {
        // Arrange
        await WithTransactionAsync("pay", "EMPLOYER", 2000m, Paid);

        // Act & Assert
        await Assert.That(() => BuildSubject().ExpectAsync(
                new ExpectMoneyBack { TransactionId = Scenario.TransactionMappings["pay"] }, CancellationToken))
            .Throws<DomainRuleException>();
    }

    [Test]
    public async Task Expect_SomeoneElsesPayment_IsNotFound()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.BankConnectionScenario.WithConnection("other-bank", OtherUsername))
            .Do(s => s.BankAccountScenario.WithAccount("other", "other-bank"));

        await WithTransactionAsync("theirs", "CONCERT TICKETS", -60m, Paid, "other");

        // Act & Assert
        await Assert.That(() => BuildSubject().ExpectAsync(
                new ExpectMoneyBack { TransactionId = Scenario.TransactionMappings["theirs"] }, CancellationToken))
            .Throws<NotFoundException>();
    }

    [Test]
    public async Task TickOff_StillToCome_IsTickedOffToday()
    {
        // Arrange
        await WithTransactionAsync("tickets", "CONCERT TICKETS", -60m, Paid);

        OwedMoney saved = await BuildSubject().ExpectAsync(
            new ExpectMoneyBack { TransactionId = Scenario.TransactionMappings["tickets"] }, CancellationToken);

        // Act
        await BuildSubject().TickOffAsync(saved.Id, new TickOffMoneyBack(), CancellationToken);

        // Assert
        OwedMoney owed = await BuildSubject().GetOwedAsync(CancellationToken).SingleAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(owed.BackOn).IsEqualTo(DateOnly.FromDateTime(DateTime.UtcNow));
            await Assert.That(owed.TickedOff).IsTrue();
        }
    }

    [Test]
    public async Task GetMoneyIn_SinceThePayment_LikeliestFirst()
    {
        // Arrange
        await WithTransactionAsync("tickets", "CONCERT TICKETS", -60m, Paid);
        await WithTransactionAsync("before", "SAM SMITH", 30m, Paid.AddDays(-2));
        await WithTransactionAsync("pay", "EMPLOYER", 2000m, Paid.AddHours(2));
        await WithTransactionAsync("sam", "SAM SMITH", 20m, Paid.AddHours(6), Saver);

        OwedMoney saved = await BuildSubject().ExpectAsync(new ExpectMoneyBack
        {
            TransactionId = Scenario.TransactionMappings["tickets"],
            Amount = 30m,
            From = "Sam"
        }, CancellationToken);

        // Act
        List<MoneyInChoice> choices = await BuildSubject().GetMoneyInAsync(saved.Id, CancellationToken)
            .ToListAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(choices.Select(static x => x.TransactionId)).IsEquivalentTo(
                [Scenario.TransactionMappings["sam"], Scenario.TransactionMappings["pay"]],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That(choices[0].Amount).IsEqualTo(20m);
            await Assert.That(choices[0].On).IsEqualTo(PaidOn);
        }
    }

    [Test]
    public async Task TickOff_WithMoneyInChosen_CameBackThatDay()
    {
        // Arrange
        await WithTransactionAsync("tickets", "CONCERT TICKETS", -60m, Paid);

        OwedMoney saved = await BuildSubject().ExpectAsync(new ExpectMoneyBack
        {
            TransactionId = Scenario.TransactionMappings["tickets"],
            Amount = 30m
        }, CancellationToken);

        await WithTransactionAsync("cash", "CASH DEPOSIT", 20m, Paid.AddHours(6));

        // Act
        await BuildSubject().TickOffAsync(saved.Id,
            new TickOffMoneyBack { TransactionId = Scenario.TransactionMappings["cash"] }, CancellationToken);

        // Assert
        OwedMoney owed = await BuildSubject().GetOwedAsync(CancellationToken).SingleAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(owed.BackOn).IsEqualTo(PaidOn);
            await Assert.That(owed.TickedOff).IsFalse();
        }
    }

    [Test]
    public async Task TickOff_WithMoneyOutChosen_IsRefused()
    {
        // Arrange
        await WithTransactionAsync("tickets", "CONCERT TICKETS", -60m, Paid);
        await WithTransactionAsync("shop", "CORNER SHOP", -5m, Paid.AddHours(6));

        OwedMoney saved = await BuildSubject().ExpectAsync(
            new ExpectMoneyBack { TransactionId = Scenario.TransactionMappings["tickets"] }, CancellationToken);

        // Act & Assert
        await Assert.That(() => BuildSubject().TickOffAsync(saved.Id,
                new TickOffMoneyBack { TransactionId = Scenario.TransactionMappings["shop"] }, CancellationToken))
            .Throws<DomainRuleException>();
    }

    [Test]
    public async Task Remove_StopsWatching()
    {
        // Arrange
        await WithTransactionAsync("tickets", "CONCERT TICKETS", -60m, Paid);

        OwedMoney saved = await BuildSubject().ExpectAsync(
            new ExpectMoneyBack { TransactionId = Scenario.TransactionMappings["tickets"] }, CancellationToken);

        // Act
        await BuildSubject().RemoveAsync(saved.Id, CancellationToken);

        // Assert
        await Assert.That(await BuildSubject().GetOwedAsync(CancellationToken).ToListAsync(CancellationToken))
            .IsEmpty();
    }

    [Test]
    public async Task TickOff_Unknown_IsNotFound() =>
        await Assert.That(() =>
                BuildSubject().TickOffAsync(Guid.NewGuid(), new TickOffMoneyBack(), CancellationToken))
            .Throws<NotFoundException>();

    private MoneyOwedService BuildSubject() =>
        new(CurrentUserFor(Username), DbContextFactory, NullLogger<MoneyOwedService>.Instance,
            new FixedTimeProvider(DateTime.UtcNow, TimeZoneInfo.Utc));
}
