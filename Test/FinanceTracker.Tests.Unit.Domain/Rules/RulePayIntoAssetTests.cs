using FinanceTracker.Domain.Assets;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.Debts;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Rules;

namespace FinanceTracker.Tests.Unit.Domain.Rules;

[Category("Domain")]
public class RulePayIntoAssetTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly DateTime At = new(2026, 10, 30, 12, 0, 0, DateTimeKind.Utc);
    private static readonly BankAccount Account = new(UserId, Guid.NewGuid(), "acc-1", "TRANSACTION", "Main", "GBP");

    [Test]
    public async Task Constructor_TwoAssets_Throws() =>
        await Assert.That(() => Rule("Both", 0, RuleAction.PayIntoAsset(Asset()), RuleAction.PayIntoAsset(Asset())))
            .Throws<ArgumentException>();

    [Test]
    public async Task Constructor_PayIntoAssetWithoutAnAsset_Throws() =>
        await Assert.That(() => Rule("None", 0, new RuleAction(RuleActionType.PayIntoAsset, null)))
            .Throws<ArgumentException>();

    [Test]
    public async Task RemoveAsset_ItsOnlyAction_DisablesTheRule()
    {
        // Arrange
        Asset asset = Asset();
        Rule rule = Rule("Pension", 0, RuleAction.PayIntoAsset(asset));

        // Act
        bool removed = rule.RemoveAsset(asset.Id);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(removed).IsTrue();
            await Assert.That(rule.Actions).IsEmpty();
            await Assert.That(rule.IsEnabled).IsFalse();
        }
    }

    [Test]
    public async Task Evaluate_Asset_FirstMatchingRuleWins()
    {
        // Arrange
        Asset first = Asset();
        Rule earlier = Rule("Earlier", 0, RuleAction.PayIntoAsset(first));
        Rule later = Rule("Later", 1, RuleAction.PayIntoAsset(Asset()));

        // Act
        RuleOutcome outcome = RuleEvaluator.Evaluate([later, earlier], Transaction());

        // Assert
        await Assert.That(outcome.Asset).IsEqualTo(new RuleAsset(first.Id, earlier.Id));
    }

    [Test]
    public async Task Apply_PaysADebtAndAnAssetAtOnce()
    {
        // Arrange
        Debt debt = new(UserId, "Mortgage", "LENDER", 200_000m, new DateOnly(2026, 1, 1), 4m, 900m);
        Asset asset = Asset();
        Rule rule = Rule("Pension", 0, RuleAction.PayDebt(debt), RuleAction.PayIntoAsset(asset));
        BankTransaction transaction = Transaction();

        // Act
        RuleEvaluator.Apply([rule], transaction, At);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(transaction.PaysDebt(debt.Id)).IsTrue();
            await Assert.That(transaction.PaysIntoAsset(asset.Id)).IsTrue();
            await Assert.That(transaction.AssetPayment!.Source).IsEqualTo(DecisionSource.Rule);
            await Assert.That(transaction.WasDecidedBy(rule.Id)).IsTrue();
        }
    }

    [Test]
    public async Task Apply_RuleNoLongerMatches_TakesTheAssetBack()
    {
        // Arrange
        Rule rule = Rule("Pension", 0, RuleAction.PayIntoAsset(Asset()));
        BankTransaction transaction = Transaction();
        RuleEvaluator.Apply([rule], transaction, At);

        // Act
        rule.Disable();
        bool changed = RuleEvaluator.Apply([rule], transaction, At);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(changed).IsTrue();
            await Assert.That(transaction.AssetPayment).IsNull();
        }
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task Apply_TheUsersAnswer_IsLeftAlone(bool paysIntoAnAsset)
    {
        // Arrange
        Asset usersAsset = Asset();
        Rule rule = Rule("Pension", 0, RuleAction.PayIntoAsset(Asset()));
        BankTransaction transaction = Transaction();

        if (paysIntoAnAsset)
        {
            transaction.PayIntoAsset(usersAsset, transaction.UserId, At);
        }
        else
        {
            transaction.PayIntoNoAsset(At);
        }

        // Act
        bool changed = RuleEvaluator.Apply([rule], transaction, At);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(changed).IsFalse();
            await Assert.That(transaction.AssetPayment!.Source).IsEqualTo(DecisionSource.User);
            await Assert.That(transaction.AssetPayment!.AssetId).IsEqualTo(paysIntoAnAsset ? usersAsset.Id : null);
        }
    }

    [Test]
    public async Task Apply_AgainUnchanged_ChangesNothing()
    {
        // Arrange
        Rule rule = Rule("Pension", 0, RuleAction.PayIntoAsset(Asset()));
        BankTransaction transaction = Transaction();
        RuleEvaluator.Apply([rule], transaction, At);

        // Act
        bool changed = RuleEvaluator.Apply([rule], transaction, At.AddHours(1));

        // Assert
        await Assert.That(changed).IsFalse();
    }

    [Test]
    public async Task PayIntoAsset_AnotherUsersAsset_Throws()
    {
        BankTransaction transaction = Transaction();
        Asset theirs = new(Guid.NewGuid(), "Home", AssetKind.Property, 250_000m, new DateOnly(2026, 1, 1), null);

        await Assert.That(() => transaction.PayIntoAsset(theirs, transaction.UserId, At))
            .Throws<DomainRuleException>();
    }

    [Test]
    public async Task RemoveDeletedAsset_OnlyThatAssetsPayment_IsDropped()
    {
        // Arrange
        Asset deleted = Asset();
        Asset kept = Asset();
        BankTransaction intoDeleted = Transaction();
        intoDeleted.PayIntoAsset(deleted, intoDeleted.UserId, At);
        BankTransaction intoKept = Transaction();
        intoKept.PayIntoAsset(kept, intoKept.UserId, At);

        // Act
        bool removed = intoDeleted.RemoveDeletedAsset(deleted.Id);
        bool removedOther = intoKept.RemoveDeletedAsset(deleted.Id);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(removed).IsTrue();
            await Assert.That(intoDeleted.AssetPayment).IsNull();
            await Assert.That(removedOther).IsFalse();
            await Assert.That(intoKept.PaysIntoAsset(kept.Id)).IsTrue();
        }
    }

    [Test]
    [Arguments(-900, 900)]
    [Arguments(250, -250)]
    public async Task AssetMovement_MoneyOutAdds_MoneyInTakesOff(int amount, int moved)
    {
        // Act
        AssetMovement movement = AssetMovement.Of(Transaction(amount), TimeZoneInfo.Utc);

        // Assert
        await Assert.That(movement).IsEqualTo(new AssetMovement(new DateOnly(2026, 10, 30), moved));
    }

    [Test]
    public async Task Constructor_PayIntoAndCostOfAnAsset_Throws() =>
        await Assert.That(() => Rule("Both", 0, RuleAction.PayIntoAsset(Asset()), RuleAction.AssetCost(Asset())))
            .Throws<ArgumentException>();

    [Test]
    public async Task Constructor_AssetCostWithoutAnAsset_Throws() =>
        await Assert.That(() => Rule("None", 0, new RuleAction(RuleActionType.AssetCost, null)))
            .Throws<ArgumentException>();

    [Test]
    public async Task RemoveAsset_ACostOfIt_DisablesTheRule()
    {
        // Arrange
        Asset asset = Asset();
        Rule rule = Rule("Fuel", 0, RuleAction.AssetCost(asset));

        // Act
        bool removed = rule.RemoveAsset(asset.Id);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(removed).IsTrue();
            await Assert.That(rule.Actions).IsEmpty();
            await Assert.That(rule.IsEnabled).IsFalse();
        }
    }

    [Test]
    public async Task Evaluate_AssetCostFirst_WinsOverALaterPayIntoAsset()
    {
        // Arrange
        Asset car = Asset();
        Rule earlier = Rule("Fuel", 0, RuleAction.AssetCost(car));
        Rule later = Rule("Pension", 1, RuleAction.PayIntoAsset(Asset()));

        // Act
        RuleOutcome outcome = RuleEvaluator.Evaluate([later, earlier], Transaction());

        // Assert
        await Assert.That(outcome.Asset).IsEqualTo(new RuleAsset(car.Id, earlier.Id, AssetLinkKind.Cost));
    }

    [Test]
    public async Task Apply_AssetCost_LinksItAsACost_LeavingItsValueAlone()
    {
        // Arrange
        Asset car = Asset();
        Rule rule = Rule("Fuel", 0, RuleAction.AssetCost(car));
        BankTransaction transaction = Transaction();

        // Act
        RuleEvaluator.Apply([rule], transaction, At);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(transaction.AssetPayment!.Kind).IsEqualTo(AssetLinkKind.Cost);
            await Assert.That(transaction.AssetPayment.Source).IsEqualTo(DecisionSource.Rule);
            await Assert.That(transaction.AssetPayment.ChangesValueOf(car.Id)).IsFalse();
        }
    }

    [Test]
    public async Task Apply_RuleChangesToAssetCost_ChangesTheKind()
    {
        // Arrange
        Asset car = Asset();
        Rule paysInto = Rule("Car", 0, RuleAction.PayIntoAsset(car));
        BankTransaction transaction = Transaction();
        RuleEvaluator.Apply([paysInto], transaction, At);
        Rule costOf = Rule("Car", 0, RuleAction.AssetCost(car));

        // Act
        bool changed = RuleEvaluator.Apply([costOf], transaction, At);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(changed).IsTrue();
            await Assert.That(transaction.AssetPayment!.Kind).IsEqualTo(AssetLinkKind.Cost);
        }
    }

    [Test]
    public async Task PayIntoAsset_AsACost_DoesntChangeItsValue()
    {
        // Arrange
        Asset car = Asset();
        BankTransaction transaction = Transaction();

        // Act
        transaction.PayIntoAsset(car, transaction.UserId, At, kind: AssetLinkKind.Cost);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(transaction.AssetPayment!.Kind).IsEqualTo(AssetLinkKind.Cost);
            await Assert.That(transaction.AssetPayment.Source).IsEqualTo(DecisionSource.User);
            await Assert.That(transaction.AssetPayment.ChangesValueOf(car.Id)).IsFalse();
        }
    }

    private static Asset Asset() =>
        new(UserId, "Pension", AssetKind.Pension, 40_000m, new DateOnly(2026, 1, 1), null);

    private static BankTransaction Transaction(decimal amount = -900m) =>
        BankTransaction.Import(Account, new TransactionDetails(Guid.NewGuid().ToString(), "PENSION CO",
            TransactionType.Debit, "PURCHASE", amount, "GBP", At, false, [], TransactionMetadata.None, false));

    private static Rule Rule(string name, int order, params RuleAction[] actions) =>
        new(UserId, name, order, RuleMatchMode.All, [
            new RuleCondition(RuleField.Description, RuleOperator.Contains, "PENSION")
        ], actions);
}
