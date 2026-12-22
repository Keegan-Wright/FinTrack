using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.Forecasting;

namespace FinanceTracker.Tests.Unit.Domain.Forecasting;

[Category("Domain")]
public class ForecastWhatIfTests
{
    private static readonly DateOnly Today = new(2026, 12, 4);
    private static readonly DateOnly Payday = new(2026, 12, 31);
    private static readonly Guid CurrentId = Guid.NewGuid();
    private static readonly Guid SaverId = Guid.NewGuid();
    private static readonly Guid PhoneId = Guid.NewGuid();
    private static readonly Guid GoalId = Guid.NewGuid();
    private static readonly Guid DebtId = Guid.NewGuid();

    [Test]
    public async Task Apply_CancelBill_TakesOutEveryPaymentOfIt()
    {
        // Act
        ForecastInputs changed = ForecastWhatIf.Apply(Inputs(),
            [new ScenarioChange(ScenarioChangeKind.CancelBill, PhoneId, 0, null, "Phone")], Context());

        // Assert
        await Assert.That(changed.Items.Any(static x => x.SourceId == PhoneId)).IsFalse();
    }

    [Test]
    public async Task Apply_ChangePay_ChangesPayFromItsDayOn()
    {
        // Act, pay of 2,500 from January
        ForecastInputs changed = ForecastWhatIf.Apply(Inputs(),
            [new ScenarioChange(ScenarioChangeKind.ChangePay, null, 2_500m, new DateOnly(2027, 1, 1), null)],
            Context());

        // Assert
        List<decimal> pay = [.. changed.Items.Where(static x => x.Kind == ForecastItemKind.Pay)
            .OrderBy(static x => x.On).Select(static x => x.Amount)];

        await Assert.That(pay).IsEquivalentTo([2_000m, 2_500m]);
    }

    [Test]
    public async Task Apply_MoreToGoal_MovesItToTheGoalsAccountEachMonthlyDay()
    {
        // Act
        ForecastInputs changed = ForecastWhatIf.Apply(Inputs(),
            [new ScenarioChange(ScenarioChangeKind.MoreToGoal, GoalId, 50m, null, "Holiday")], Context());

        // Assert
        List<ForecastItem> added = [.. changed.Items.Where(static x => x.Kind == ForecastItemKind.WhatIf)];

        using (Assert.Multiple())
        {
            await Assert.That(added.Select(static x => x.On)).IsEquivalentTo([Payday, Payday.AddMonths(1)]);
            await Assert.That(added.All(static x => x.Amount == -50m && x.AccountId == CurrentId)).IsTrue();
            await Assert.That(added.All(static x => x.MovedTo == SaverId && x.Name == "Holiday")).IsTrue();
        }
    }

    [Test]
    public async Task Apply_MoreToDebt_LeavesTheirAccountsWhenItsAccountIsntFollowed()
    {
        // Act
        ForecastInputs changed = ForecastWhatIf.Apply(Inputs(),
            [new ScenarioChange(ScenarioChangeKind.MoreToDebt, DebtId, 100m, null, "Car loan")], Context());

        // Assert
        List<ForecastItem> added = [.. changed.Items.Where(static x => x.Kind == ForecastItemKind.WhatIf)];

        using (Assert.Multiple())
        {
            await Assert.That(added).Count().IsEqualTo(2);
            await Assert.That(added.All(static x => x.Amount == -100m && x.MovedTo == null)).IsTrue();
        }
    }

    [Test]
    public async Task Apply_OneOffSpend_TakesItOnItsDay()
    {
        // Act
        ForecastInputs changed = ForecastWhatIf.Apply(Inputs(),
            [new ScenarioChange(ScenarioChangeKind.OneOffSpend, null, 300m, Today.AddDays(5), null)], Context());

        // Assert
        ForecastItem spend = changed.Items.Single(static x => x.Kind == ForecastItemKind.WhatIf);

        using (Assert.Multiple())
        {
            await Assert.That(spend.On).IsEqualTo(Today.AddDays(5));
            await Assert.That(spend.Amount).IsEqualTo(-300m);
            await Assert.That(spend.Name).IsEqualTo("One-off spend");
        }
    }

    [Test]
    public async Task Apply_OneOffSpendAfterTheForecast_ChangesNothing()
    {
        // Act
        ForecastInputs changed = ForecastWhatIf.Apply(Inputs(),
            [new ScenarioChange(ScenarioChangeKind.OneOffSpend, null, 300m, Today.AddYears(1), "Later")], Context());

        // Assert
        await Assert.That(changed.Items).Count().IsEqualTo(Inputs().Items.Count);
    }

    [Test]
    public async Task Apply_NewBill_TakesItOnEachOfItsDaysFromTheFirst()
    {
        // Act, 30 a month from 31 December, the forecast running to 4 February
        ForecastInputs changed = ForecastWhatIf.Apply(Inputs(),
            [new ScenarioChange(ScenarioChangeKind.NewBill, null, 30m, new DateOnly(2026, 12, 31), "Gym",
                BillFrequency.Monthly)], Context());

        // Assert, the month end kept
        List<ForecastItem> added = [.. changed.Items.Where(static x => x.Kind == ForecastItemKind.WhatIf)];

        using (Assert.Multiple())
        {
            await Assert.That(added.Select(static x => x.On))
                .IsEquivalentTo([new DateOnly(2026, 12, 31), new DateOnly(2027, 1, 31)]);

            await Assert.That(added.All(static x => x.Amount == -30m && x.Name == "Gym")).IsTrue();
        }
    }

    [Test]
    public async Task Apply_NewWeeklyBillStartedBefore_OnlyTakesItFromToday()
    {
        // Act, weekly from a week ago
        ForecastInputs changed = ForecastWhatIf.Apply(Inputs(),
            [new ScenarioChange(ScenarioChangeKind.NewBill, null, 10m, Today.AddDays(-7), null,
                BillFrequency.Weekly)], Context());

        // Assert
        List<ForecastItem> added = [.. changed.Items.Where(static x => x.Kind == ForecastItemKind.WhatIf)];

        using (Assert.Multiple())
        {
            await Assert.That(added[0].On).IsEqualTo(Today);
            await Assert.That(added[0].Name).IsEqualTo("New bill");
            await Assert.That(added.All(static x => x.On <= Today.AddMonths(2))).IsTrue();
        }
    }

    [Test]
    public async Task Apply_PersonalLoan_BringsItInThenRepaysItEachMonth()
    {
        // Act, 5,000 into the account on the 10th repaid at 250 a month for 24 months
        ForecastInputs changed = ForecastWhatIf.Apply(Inputs(),
            [new ScenarioChange(ScenarioChangeKind.TakeLoan, null, 5_000m, Today.AddDays(6), "Car loan",
                Repayment: 250m, Months: 24, ArrivesInAccount: true)], Context());

        // Assert, only what falls in the forecast's two months
        List<ForecastItem> added = [.. changed.Items.Where(static x => x.Kind == ForecastItemKind.WhatIf)
            .OrderBy(static x => x.On)];

        using (Assert.Multiple())
        {
            await Assert.That(added.Select(static x => x.Amount)).IsEquivalentTo([5_000m, -250m]);
            await Assert.That(added[1].On).IsEqualTo(Today.AddDays(6).AddMonths(1));
            await Assert.That(added[1].Name).IsEqualTo("Car loan repayment");
        }
    }

    [Test]
    public async Task Apply_CarFinance_TakesOnlyTheDepositAndRepayments()
    {
        // Act, 20,000 to the seller with 1,000 down, 300 a month for 36 months
        ForecastInputs changed = ForecastWhatIf.Apply(Inputs(),
            [new ScenarioChange(ScenarioChangeKind.TakeLoan, null, 20_000m, Today.AddDays(6), "Car",
                Repayment: 300m, Months: 36, Deposit: 1_000m, ArrivesInAccount: false)], Context());

        // Assert
        List<ForecastItem> added = [.. changed.Items.Where(static x => x.Kind == ForecastItemKind.WhatIf)
            .OrderBy(static x => x.On)];

        using (Assert.Multiple())
        {
            await Assert.That(added.Select(static x => x.Amount)).IsEquivalentTo([-1_000m, -300m]);
            await Assert.That(added[0].Name).IsEqualTo("Car deposit");
        }
    }

    [Test]
    public async Task Apply_GoalGone_ChangesNothing()
    {
        // Act
        ForecastInputs changed = ForecastWhatIf.Apply(Inputs(),
            [new ScenarioChange(ScenarioChangeKind.MoreToGoal, Guid.NewGuid(), 50m, null, "Gone")], Context());

        // Assert
        await Assert.That(changed.Items).Count().IsEqualTo(Inputs().Items.Count);
    }

    [Test]
    public async Task Apply_LeavesTheInputsAsTheyWere()
    {
        // Arrange
        ForecastInputs inputs = Inputs();

        // Act
        ForecastWhatIf.Apply(inputs, [new ScenarioChange(ScenarioChangeKind.CancelBill, PhoneId, 0, null, null)],
            Context());

        // Assert
        await Assert.That(inputs.Items.Any(static x => x.SourceId == PhoneId)).IsTrue();
    }

    [Test]
    [Arguments(ScenarioChangeKind.CancelBill, false)]
    [Arguments(ScenarioChangeKind.MoreToGoal, true)]
    [Arguments(ScenarioChangeKind.MoreToDebt, true)]
    public async Task IsGone_SaysWhetherWhatItsForIsStillThere(ScenarioChangeKind kind, bool gone)
    {
        // Arrange, a bill that's still there, a goal and debt that aren't
        ScenarioChange change = new(kind, kind == ScenarioChangeKind.CancelBill ? PhoneId : Guid.NewGuid(), 10m, null,
            null);

        // Act & Assert
        await Assert.That(ForecastWhatIf.IsGone(change, new HashSet<Guid> { PhoneId }, Context())).IsEqualTo(gone);
    }

    private static ForecastInputs Inputs() =>
        new(Today, Today.AddMonths(2), Payday,
            [new ForecastAccount(CurrentId, "Current", 1_000m, false), new ForecastAccount(SaverId, "Saver", 0m, true)],
            [
                new ForecastItem(Today.AddDays(6), CurrentId, -30m, "Phone", ForecastItemKind.Bill, SourceId: PhoneId),
                new ForecastItem(Today.AddDays(6).AddMonths(1), CurrentId, -30m, "Phone", ForecastItemKind.Bill,
                    SourceId: PhoneId),
                new ForecastItem(Payday, CurrentId, 2_000m, "Pay", ForecastItemKind.Pay),
                new ForecastItem(Payday.AddMonths(1), CurrentId, 2_000m, "Pay", ForecastItemKind.Pay)
            ],
            []);

    private static WhatIfContext Context() =>
        new([Payday, Payday.AddMonths(1)], CurrentId,
            new Dictionary<Guid, WhatIfTarget> { [GoalId] = new("Holiday", SaverId) },
            new Dictionary<Guid, WhatIfTarget> { [DebtId] = new("Car loan", null) });
}
