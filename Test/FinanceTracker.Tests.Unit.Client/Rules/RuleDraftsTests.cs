using FinanceTracker.Client.Components.Rules;
using FinanceTracker.Contracts.Rules;

namespace FinanceTracker.Tests.Unit.Client.Rules;

public class RuleDraftsTests
{
    [Test]
    public async Task WithEnabled_KeepsTheBillAndDebtItsActionsPay()
    {
        // Arrange
        Guid billId = Guid.NewGuid();
        Guid debtId = Guid.NewGuid();
        Rule rule = new()
        {
            Name = "Payments",
            IsEnabled = true,
            Actions =
            [
                new RuleAction { Type = RuleActionType.PayBill, BillId = billId },
                new RuleAction { Type = RuleActionType.PayDebt, DebtId = debtId }
            ]
        };

        // Act
        SaveRule draft = RuleDrafts.WithEnabled(rule, false);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(draft.IsEnabled).IsFalse();
            await Assert.That(draft.Actions[0].BillId).IsEqualTo(billId);
            await Assert.That(draft.Actions[1].DebtId).IsEqualTo(debtId);
        }
    }
}
