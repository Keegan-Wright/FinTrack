using FinanceTracker.Domain.Assets;
using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.SavingsGoals;

namespace FinanceTracker.Tests.Unit.Domain.Bills;

[Category("Domain")]
public class BillTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly Guid AccountId = Guid.NewGuid();

    [Test]
    public async Task Constructor_ManualWithASourceId_Throws() =>
        await Assert.That(() => Build(BillFrequency.Monthly, new DateOnly(2026, 1, 15), BillSource.Manual,
            Guid.NewGuid())).Throws<ArgumentException>();

    [Test]
    public async Task Constructor_StandingOrderWithoutASourceId_Throws() =>
        await Assert.That(() => Build(BillFrequency.Monthly, new DateOnly(2026, 1, 15), BillSource.StandingOrder))
            .Throws<ArgumentException>();

    [Test]
    public async Task Constructor_ZeroAmount_Throws() =>
        await Assert.That(() => new Bill(UserId, AccountId, "Rent", "Landlord", BillFrequency.Monthly, 0,
            new DateOnly(2026, 1, 1), BillSource.Manual)).Throws<ArgumentOutOfRangeException>();

    [Test]
    public async Task DueDatesBetween_MonthlyOnThe31st_FallsOnTheLastDayOfShortMonthsWithoutDrifting()
    {
        // Arrange
        Bill bill = Build(BillFrequency.Monthly, new DateOnly(2026, 1, 31));

        // Act
        List<DateOnly> due = bill.DueDatesBetween(new DateOnly(2026, 1, 1), new DateOnly(2026, 4, 30)).ToList();

        // Assert
        await Assert.That(due).IsEquivalentTo([
            new DateOnly(2026, 1, 31), new DateOnly(2026, 2, 28), new DateOnly(2026, 3, 31),
            new DateOnly(2026, 4, 30)
        ]);
    }

    [Test]
    [Arguments(BillFrequency.Weekly, 7)]
    [Arguments(BillFrequency.Fortnightly, 14)]
    [Arguments(BillFrequency.FourWeekly, 28)]
    public async Task DueDatesBetween_WeekBased_StepsByDays(BillFrequency frequency, int days)
    {
        // Arrange
        DateOnly start = new(2026, 1, 5);
        Bill bill = Build(frequency, start);

        // Act
        List<DateOnly> due = bill.DueDatesBetween(start, start.AddDays(days * 3)).ToList();

        // Assert
        await Assert.That(due).IsEquivalentTo([
            start, start.AddDays(days), start.AddDays(days * 2), start.AddDays(days * 3)
        ]);
    }

    [Test]
    public async Task DueDatesBetween_BeforeItStarts_LeavesThoseOut()
    {
        // Arrange
        Bill bill = Build(BillFrequency.Monthly, new DateOnly(2026, 3, 10));

        // Act
        List<DateOnly> due = bill.DueDatesBetween(new DateOnly(2026, 1, 1), new DateOnly(2026, 4, 30)).ToList();

        // Assert
        await Assert.That(due).IsEquivalentTo([new DateOnly(2026, 3, 10), new DateOnly(2026, 4, 10)]);
    }

    [Test]
    public async Task DueDatesBetween_AfterItEnded_LeavesThoseOut()
    {
        // Arrange
        Bill bill = Build(BillFrequency.Monthly, new DateOnly(2026, 1, 10));
        bill.End(new DateOnly(2026, 2, 20));

        // Act
        List<DateOnly> due = bill.DueDatesBetween(new DateOnly(2026, 1, 1), new DateOnly(2026, 6, 30)).ToList();

        // Assert
        await Assert.That(due).IsEquivalentTo([new DateOnly(2026, 1, 10), new DateOnly(2026, 2, 10)]);
    }

    [Test]
    public async Task DueDatesBetween_AnchorAfterTheRange_CountsBack()
    {
        // Arrange
        Bill bill = Build(BillFrequency.Quarterly, new DateOnly(2025, 1, 15));
        bill.Reschedule(BillFrequency.Quarterly, new DateOnly(2027, 1, 15));

        // Act
        List<DateOnly> due = bill.DueDatesBetween(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31)).ToList();

        // Assert
        await Assert.That(due).IsEquivalentTo([
            new DateOnly(2026, 1, 15), new DateOnly(2026, 4, 15), new DateOnly(2026, 7, 15),
            new DateOnly(2026, 10, 15)
        ]);
    }

    [Test]
    public async Task NextDue_OnADueDate_IsThatDay() =>
        await Assert.That(Build(BillFrequency.Monthly, new DateOnly(2026, 1, 10)).NextDue(new DateOnly(2026, 5, 10)))
            .IsEqualTo(new DateOnly(2026, 5, 10));

    [Test]
    public async Task NextDue_Yearly_FindsNextYears() =>
        await Assert.That(Build(BillFrequency.Yearly, new DateOnly(2026, 3, 1)).NextDue(new DateOnly(2026, 3, 2)))
            .IsEqualTo(new DateOnly(2027, 3, 1));

    [Test]
    public async Task NextDue_Ended_IsNull()
    {
        // Arrange
        Bill bill = Build(BillFrequency.Monthly, new DateOnly(2026, 1, 10));
        bill.End(new DateOnly(2026, 3, 1));

        // Act & Assert
        await Assert.That(bill.NextDue(new DateOnly(2026, 3, 2))).IsNull();
    }

    [Test]
    [Arguments(2026, 2, 7, 2026, 2, 10)]
    [Arguments(2026, 2, 14, 2026, 2, 10)]
    [Arguments(2026, 2, 26, 2026, 3, 10)]
    [Arguments(2026, 1, 5, 2026, 1, 10)]
    [Arguments(2025, 12, 12, 2025, 12, 10)]
    [Arguments(2025, 11, 10, 2025, 11, 10)]
    public async Task NearestDue_IsTheClosestDueDate_TheFirstForAPaymentJustBeforeIt(int year, int month, int day,
        int dueYear,
        int dueMonth, int dueDay) =>
        await Assert.That(Build(BillFrequency.Monthly, new DateOnly(2026, 1, 10))
                .NearestDue(new DateOnly(year, month, day)))
            .IsEqualTo(new DateOnly(dueYear, dueMonth, dueDay));

    [Test]
    public async Task ChangeAmount_FromADay_LeavesTheDaysBefore()
    {
        // Arrange
        Bill bill = Build(BillFrequency.Monthly, new DateOnly(2026, 1, 10), amount: 10.99m);

        // Act
        bool changed = bill.ChangeAmount(12.99m, new DateOnly(2026, 4, 11));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(changed).IsTrue();
            await Assert.That(bill.ExpectedOn(new DateOnly(2026, 4, 10))).IsEqualTo(10.99m);
            await Assert.That(bill.ExpectedOn(new DateOnly(2026, 5, 10))).IsEqualTo(12.99m);
            await Assert.That(bill.ExpectedAmount).IsEqualTo(12.99m);
        }
    }

    [Test]
    public async Task ChangeAmount_ToWhatItAlreadyIs_ChangesNothing()
    {
        // Arrange
        Bill bill = Build(BillFrequency.Monthly, new DateOnly(2026, 1, 10), amount: 10.99m);

        // Act
        bool changed = bill.ChangeAmount(10.99m, new DateOnly(2026, 4, 11));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(changed).IsFalse();
            await Assert.That(bill.Amounts).Count().IsEqualTo(1);
        }
    }

    [Test]
    public async Task ChangeAmount_BeforeALaterChange_ReplacesIt()
    {
        // Arrange
        Bill bill = Build(BillFrequency.Monthly, new DateOnly(2026, 1, 10), amount: 10m);
        bill.ChangeAmount(12m, new DateOnly(2026, 6, 1));

        // Act
        bill.ChangeAmount(11m, new DateOnly(2026, 3, 1));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(bill.ExpectedOn(new DateOnly(2026, 7, 10))).IsEqualTo(11m);
            await Assert.That(bill.Amounts).Count().IsEqualTo(2);
        }
    }

    [Test]
    [Arguments(100, true)]
    [Arguments(105, true)]
    [Arguments(95, true)]
    [Arguments(105.01, false)]
    [Arguments(94.99, false)]
    public async Task IsExpected_WithinTheDefaultTolerance(double paid, bool expected) =>
        await Assert.That(Build(BillFrequency.Monthly, new DateOnly(2026, 1, 10), amount: 100m)
            .IsExpected((decimal)paid, new DateOnly(2026, 2, 10))).IsEqualTo(expected);

    [Test]
    public async Task IsExpected_NoTolerance_OnlyTheExactAmount()
    {
        // Arrange
        Bill bill = Build(BillFrequency.Monthly, new DateOnly(2026, 1, 10), amount: 100m);

        // Act
        bill.ChangeTolerance(0);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(bill.IsExpected(100m, new DateOnly(2026, 2, 10))).IsTrue();
            await Assert.That(bill.IsExpected(100.01m, new DateOnly(2026, 2, 10))).IsFalse();
        }
    }

    [Test]
    public async Task ChangeTolerance_Over100_Throws() =>
        await Assert.That(() => Build(BillFrequency.Monthly, new DateOnly(2026, 1, 10)).ChangeTolerance(101))
            .Throws<ArgumentOutOfRangeException>();

    [Test]
    public async Task FollowPrice_ChangedPeriod_ExpectsTheNewPriceFromTheDayAfterItsDueDate()
    {
        // Arrange
        Bill bill = Build(BillFrequency.Monthly, new DateOnly(2026, 1, 10), amount: 10.99m);

        BillPeriod changed = new(new DateOnly(2026, 3, 10), 10.99m, BillState.Changed, 12.99m,
            new DateOnly(2026, 3, 8), [Guid.NewGuid()]);

        // Act
        bool followed = bill.FollowPrice(changed);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(followed).IsTrue();
            await Assert.That(bill.ExpectedOn(new DateOnly(2026, 3, 10))).IsEqualTo(10.99m);
            await Assert.That(bill.ExpectedOn(new DateOnly(2026, 4, 10))).IsEqualTo(12.99m);
        }
    }

    [Test]
    public async Task FollowPrice_PaidAsExpected_ChangesNothing()
    {
        // Arrange
        Bill bill = Build(BillFrequency.Monthly, new DateOnly(2026, 1, 10), amount: 10.99m);

        BillPeriod paid = new(new DateOnly(2026, 3, 10), 10.99m, BillState.Paid, 10.99m, new DateOnly(2026, 3, 10),
            [Guid.NewGuid()]);

        // Act & Assert
        await Assert.That(bill.FollowPrice(paid)).IsFalse();
    }

    [Test]
    public async Task FollowPrice_ChangedPeriod_KeepsTheChangeOnTheDayItWasPaid()
    {
        // Arrange
        Bill bill = Build(BillFrequency.Monthly, new DateOnly(2026, 1, 10), amount: 10.99m);

        BillPeriod changed = new(new DateOnly(2026, 3, 10), 10.99m, BillState.Changed, 12.99m,
            new DateOnly(2026, 3, 8), [Guid.NewGuid()]);

        // Act
        bill.FollowPrice(changed);

        // Assert
        await Assert.That(bill.PriceChanges).IsEquivalentTo([
            new BillPriceChange(new DateOnly(2026, 3, 8), 10.99m, 12.99m, FromPastPayments: false)
        ]);
    }

    [Test]
    public async Task FollowBankAmount_NewAmount_KeepsItOnceAsAChange()
    {
        // Arrange
        Bill bill = Build(BillFrequency.Monthly, new DateOnly(2026, 1, 10), BillSource.StandingOrder,
            Guid.NewGuid(), amount: 500m);

        // Act, the bank says the same thing on the next sync too
        bill.FollowBankAmount(525m, new DateOnly(2026, 4, 10));
        bill.FollowBankAmount(525m, new DateOnly(2026, 4, 10));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(bill.ExpectedOn(new DateOnly(2026, 4, 10))).IsEqualTo(525m);

            await Assert.That(bill.PriceChanges).IsEquivalentTo([
                new BillPriceChange(new DateOnly(2026, 4, 10), 500m, 525m, FromPastPayments: false)
            ]);
        }
    }

    [Test]
    public async Task ForgetPriceChangesNotPaid_PaymentsAddedUp_PutsThePriceBack()
    {
        // Arrange, three payments of 690.24 once added up into the first period and followed as a price change
        Bill bill = Build(BillFrequency.Monthly, new DateOnly(2026, 11, 10), amount: 690.24m);
        DateOnly due = new(2026, 11, 10);
        bill.FollowPrice(new BillPeriod(due, 690.24m, BillState.Changed, 1380.48m, due, [Guid.NewGuid()]));
        bill.FollowPrice(new BillPeriod(due, 690.24m, BillState.Changed, 2070.72m, due, [Guid.NewGuid()]));
        BillPeriod nowPaid = new(due, 690.24m, BillState.Paid, 690.24m, due, [Guid.NewGuid()]);

        // Act
        bool forgot = bill.ForgetPriceChangesNotPaid([nowPaid]);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(forgot).IsTrue();
            await Assert.That(bill.PriceChanges).IsEmpty();
            await Assert.That(bill.ExpectedAmount).IsEqualTo(690.24m);
            await Assert.That(bill.Amounts).IsEquivalentTo([new BillAmount(due, 690.24m)]);
        }
    }

    [Test]
    public async Task ForgetPriceChangesNotPaid_ARealChange_IsKept()
    {
        // Arrange
        Bill bill = Build(BillFrequency.Monthly, new DateOnly(2026, 1, 10), amount: 10.99m);

        BillPeriod changed = new(new DateOnly(2026, 3, 10), 10.99m, BillState.Changed, 12.99m,
            new DateOnly(2026, 3, 8), [Guid.NewGuid()]);

        bill.FollowPrice(changed);

        // Act
        bool forgot = bill.ForgetPriceChangesNotPaid([changed]);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(forgot).IsFalse();
            await Assert.That(bill.PriceChanges.Count).IsEqualTo(1);
            await Assert.That(bill.ExpectedAmount).IsEqualTo(12.99m);
        }
    }

    [Test]
    public async Task ForgetPriceChangesNotPaid_NoPeriodPaidThatDay_IsKept()
    {
        // Arrange, e.g. the bank's amount for its next payment
        Bill bill = Build(BillFrequency.Monthly, new DateOnly(2026, 1, 10), amount: 10.99m);
        bill.FollowBankAmount(12.99m, new DateOnly(2026, 4, 10));

        // Act
        bool forgot = bill.ForgetPriceChangesNotPaid([]);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(forgot).IsFalse();
            await Assert.That(bill.ExpectedAmount).IsEqualTo(12.99m);
        }
    }

    [Test]
    public async Task ChangeAmount_ByTheUser_IsNotAPriceChange()
    {
        // Arrange
        Bill bill = Build(BillFrequency.Monthly, new DateOnly(2026, 1, 10), amount: 10.99m);

        // Act
        bill.ChangeAmount(11.99m, new DateOnly(2026, 2, 1));

        // Assert
        await Assert.That(bill.PriceChanges).IsEmpty();
    }

    [Test]
    public async Task RebuildPriceHistory_OnlyOnceAndWithoutRepeatingAChangeAlreadyKept()
    {
        // Arrange, the sync kept March's change before the rebuild ran
        Bill bill = Build(BillFrequency.Monthly, new DateOnly(2026, 1, 10), amount: 10.99m);

        bill.FollowPrice(new BillPeriod(new DateOnly(2026, 3, 10), 10.99m, BillState.Changed, 12.99m,
            new DateOnly(2026, 3, 8), [Guid.NewGuid()]));

        BillPriceChange earlier = new(new DateOnly(2025, 6, 8), 8.99m, 10.99m, FromPastPayments: true);
        BillPriceChange same = new(new DateOnly(2026, 3, 8), 10.99m, 12.99m, FromPastPayments: true);

        // Act
        bool first = bill.RebuildPriceHistory([earlier, same]);
        bool second = bill.RebuildPriceHistory([new BillPriceChange(new DateOnly(2024, 1, 1), 1m, 2m, true)]);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(first).IsTrue();
            await Assert.That(second).IsFalse();
            await Assert.That(bill.PriceHistoryRebuilt).IsTrue();

            await Assert.That(bill.PriceChanges.Select(static x => x.On))
                .IsEquivalentTo([new DateOnly(2025, 6, 8), new DateOnly(2026, 3, 8)],
                    TUnit.Assertions.Enums.CollectionOrdering.Matching);
        }
    }

    [Test]
    public async Task LinkSavingsGoal_AimsItAtTheNextPayment()
    {
        // Arrange
        Bill bill = Build(BillFrequency.Yearly, new DateOnly(2026, 3, 21), amount: 640m);
        SavingsGoal goal = new(UserId, "Car insurance", 0, 0, 0, null);

        // Act
        bill.LinkSavingsGoal(goal, new DateOnly(2026, 12, 5));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(bill.SavingsGoalId).IsEqualTo(goal.Id);
            await Assert.That(goal.Target).IsEqualTo(640m);
            await Assert.That(goal.TargetDate).IsEqualTo(new DateTime(2027, 3, 21));
        }
    }

    [Test]
    public async Task AimGoal_OnceAPaymentIsDue_RollsOnToTheNext()
    {
        // Arrange
        Bill bill = Build(BillFrequency.Quarterly, new DateOnly(2026, 1, 15), amount: 120m);
        SavingsGoal goal = new(UserId, "Water", 0, 0, 0, null);
        bill.LinkSavingsGoal(goal, new DateOnly(2026, 4, 1));

        // Act
        bool unchanged = bill.AimGoal(goal, new DateOnly(2026, 4, 15));
        bool rolled = bill.AimGoal(goal, new DateOnly(2026, 4, 16));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(unchanged).IsFalse();
            await Assert.That(rolled).IsTrue();
            await Assert.That(goal.TargetDate).IsEqualTo(new DateTime(2026, 7, 15));
        }
    }

    [Test]
    public async Task LinkSavingsGoal_AnotherUsersGoal_Throws() =>
        await Assert.That(() => Build(BillFrequency.Yearly, new DateOnly(2026, 3, 21))
                .LinkSavingsGoal(new SavingsGoal(Guid.NewGuid(), "Theirs", 0, 0, 0, null), new DateOnly(2026, 1, 1)))
            .Throws<DomainRuleException>();

    [Test]
    public async Task ChangeEndDates_KeepsBoth()
    {
        // Arrange
        Bill bill = Build(BillFrequency.Monthly, new DateOnly(2026, 1, 10));

        // Act
        bill.ChangeEndDates(new DateOnly(2026, 2, 1), new DateOnly(2027, 1, 10));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(bill.TrialEndsOn).IsEqualTo(new DateOnly(2026, 2, 1));
            await Assert.That(bill.ContractEndsOn).IsEqualTo(new DateOnly(2027, 1, 10));
        }
    }

    [Test]
    public async Task EndThenReopen_IsDueAgain()
    {
        // Arrange
        Bill bill = Build(BillFrequency.Monthly, new DateOnly(2026, 1, 10));
        bill.End(new DateOnly(2026, 2, 1));

        // Act
        bool reopened = bill.Reopen();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(reopened).IsTrue();
            await Assert.That(bill.HasEnded).IsFalse();
            await Assert.That(bill.NextDue(new DateOnly(2026, 6, 1))).IsEqualTo(new DateOnly(2026, 6, 10));
        }
    }

    [Test]
    public async Task EndByUser_ReopenFromASyncLeavesItEnded()
    {
        // Arrange
        Bill bill = Build(BillFrequency.Monthly, new DateOnly(2026, 1, 10));
        bill.EndByUser(new DateOnly(2026, 3, 1));

        // Act
        bool reopened = bill.Reopen();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(reopened).IsFalse();
            await Assert.That(bill.EndedOn).IsEqualTo(new DateOnly(2026, 3, 1));
            await Assert.That(bill.EndedByUser).IsTrue();
        }
    }

    [Test]
    public async Task EndByUser_AlreadyEndedByTheBank_KeepsTheDayItEnded()
    {
        // Arrange
        Bill bill = Build(BillFrequency.Monthly, new DateOnly(2026, 1, 10));
        bill.End(new DateOnly(2026, 2, 1));

        // Act
        bool changed = bill.EndByUser(new DateOnly(2026, 3, 1));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(changed).IsTrue();
            await Assert.That(bill.EndedOn).IsEqualTo(new DateOnly(2026, 2, 1));
            await Assert.That(bill.EndedByUser).IsTrue();
        }
    }

    [Test]
    public async Task ReopenByUser_EndedByTheUser_IsDueAgain()
    {
        // Arrange
        Bill bill = Build(BillFrequency.Monthly, new DateOnly(2026, 1, 10));
        bill.EndByUser(new DateOnly(2026, 3, 1));

        // Act
        bool reopened = bill.ReopenByUser();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(reopened).IsTrue();
            await Assert.That(bill.HasEnded).IsFalse();
            await Assert.That(bill.EndedByUser).IsFalse();
        }
    }

    [Test]
    public async Task End_AlreadyEnded_KeepsTheFirstDay()
    {
        // Arrange
        Bill bill = Build(BillFrequency.Monthly, new DateOnly(2026, 1, 10));
        bill.End(new DateOnly(2026, 2, 1));

        // Act
        bool ended = bill.End(new DateOnly(2026, 3, 1));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(ended).IsFalse();
            await Assert.That(bill.EndedOn).IsEqualTo(new DateOnly(2026, 2, 1));
        }
    }

    [Test]
    public async Task CostOf_AnAsset_ThenNone_LinksAndUnlinks()
    {
        // Arrange
        Bill bill = Build(BillFrequency.Monthly, new DateOnly(2026, 1, 1));
        Asset car = new(UserId, "Car", AssetKind.Vehicle, 8_000m, new DateOnly(2026, 1, 1), null);

        // Act
        bill.CostOf(car);
        Guid? linked = bill.AssetId;
        bill.CostOf(null);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(linked).IsEqualTo(car.Id);
            await Assert.That(bill.AssetId).IsNull();
        }
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task UnlinkAsset_OnlyTheDeletedOne(bool deletedIsItsAsset)
    {
        // Arrange
        Bill bill = Build(BillFrequency.Monthly, new DateOnly(2026, 1, 1));
        Asset car = new(UserId, "Car", AssetKind.Vehicle, 8_000m, new DateOnly(2026, 1, 1), null);
        bill.CostOf(car);
        Guid deleted = deletedIsItsAsset ? car.Id : Guid.NewGuid();

        // Act
        bool unlinked = bill.UnlinkAsset(deleted);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(unlinked).IsEqualTo(deletedIsItsAsset);
            await Assert.That(bill.AssetId).IsEqualTo(deletedIsItsAsset ? null : car.Id);
        }
    }

    private static Bill Build(BillFrequency frequency, DateOnly startsOn, BillSource source = BillSource.Manual,
        Guid? sourceId = null, decimal amount = 9.99m) =>
        new(UserId, AccountId, "Streaming", "Streamco", frequency, amount, startsOn, source, sourceId);
}
