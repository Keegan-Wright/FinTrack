using FinanceTracker.Client.Components.Forecast;
using FinanceTracker.Contracts.Forecasting;

namespace FinanceTracker.Tests.Unit.Client.Forecast;

public class WhatIfTextTests
{
    [Test]
    [Arguments(ScenarioChangeKind.CancelBill, "Phone", 0, "Cancel Phone")]
    [Arguments(ScenarioChangeKind.MoreToGoal, "Holiday", 50, "£50.00 more a month to Holiday")]
    [Arguments(ScenarioChangeKind.MoreToDebt, "Car loan", 100, "£100.00 more a month off Car loan")]
    [Arguments(ScenarioChangeKind.ChangePay, null, 2100, "Pay of £2,100.00 from Fri 1 Jan")]
    [Arguments(ScenarioChangeKind.OneOffSpend, "New sofa", 800, "New sofa, £800.00 on Fri 1 Jan")]
    public async Task Describe_SaysWhatTheChangeDoes(ScenarioChangeKind kind, string? name, int amount,
        string text)
    {
        // Arrange
        using CultureScope culture = new();
        ScenarioChange change = new() { Kind = kind, Name = name, Amount = amount, On = new DateOnly(2027, 1, 1) };

        // Act & Assert
        await Assert.That(WhatIfText.Describe(change)).IsEqualTo(text);
    }

    [Test]
    public async Task Describe_NewBillAndLoan_SayHowOftenAndHowLong()
    {
        // Arrange
        using CultureScope culture = new();
        ScenarioChange gym = new()
        {
            Kind = ScenarioChangeKind.NewBill, Name = "Gym", Amount = 30m, On = new DateOnly(2027, 1, 1),
            Frequency = FinanceTracker.Contracts.Bills.BillFrequency.Monthly
        };

        ScenarioChange loan = new()
        {
            Kind = ScenarioChangeKind.TakeLoan, Name = "Car loan", Amount = 5_000m, On = new DateOnly(2027, 1, 1),
            Repayment = 250m, Months = 24, Deposit = 500m
        };

        // Act & Assert
        using (Assert.Multiple())
        {
            await Assert.That(WhatIfText.Describe(gym)).IsEqualTo("Gym, £30.00 monthly from Fri 1 Jan");

            await Assert.That(WhatIfText.Describe(loan))
                .IsEqualTo("Car loan, £5,000.00 to the seller on Fri 1 Jan with £500.00 down, then £250.00 a month " +
                           "for 24 months");
        }
    }

    [Test]
    public async Task Sooner_SaysHowManyMonths()
    {
        // Act & Assert
        using (Assert.Multiple())
        {
            await Assert.That(WhatIfText.Sooner(new DateOnly(2027, 6, 1), new DateOnly(2027, 3, 1)))
                .IsEqualTo("3 months sooner");

            await Assert.That(WhatIfText.Sooner(new DateOnly(2027, 6, 1), new DateOnly(2027, 7, 1)))
                .IsEqualTo("1 month later");

            await Assert.That(WhatIfText.Sooner(new DateOnly(2027, 6, 1), new DateOnly(2027, 6, 20))).IsNull();
            await Assert.That(WhatIfText.Sooner(null, new DateOnly(2027, 6, 1))).IsNull();
        }
    }

    [Test]
    public async Task Choices_FromTheForecast_ListEachBillOnceAndWhetherThereIsPay()
    {
        // Act
        WhatIfChoices choices = WhatIfChoices.From(Forecasts.Spring(), [], []);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(choices.Bills).IsEquivalentTo([new WhatIfChoice(Forecasts.RentId, "Rent")]);
            await Assert.That(choices.HasPay).IsTrue();
            await Assert.That(choices.Today).IsEqualTo(new DateOnly(2026, 3, 14));
        }
    }
}
