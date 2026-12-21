using FinanceTracker.Contracts.Rules;
using FinanceTracker.Contracts.Validation;
using FinanceTracker.Tests.Unit.Shared;
using FluentValidation.Results;

namespace FinanceTracker.Tests.Unit.Infrastructure.Validators;

public class SaveRuleValidatorTests : UnitTestBase
{
    private static readonly Guid TagId = Guid.CreateVersion7();

    private readonly SaveRuleValidator _subject = new();

    [Test]
    public async Task ValidateAsync_NameConditionAndAction_IsValid()
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(Valid(), CancellationToken);

        // Assert
        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task ValidateAsync_NoNameConditionsOrActions_IsInvalid()
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(new SaveRule(), CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.PropertyName)).IsEquivalentTo(
            [nameof(SaveRule.Name), nameof(SaveRule.Conditions), nameof(SaveRule.Actions)]);
    }

    [Test]
    public async Task ValidateAsync_InvalidCondition_IsInvalid()
    {
        // Arrange
        SaveRule rule = Valid();
        rule.Conditions[0].Operator = RuleOperator.Between;

        // Act
        ValidationResult result = await _subject.ValidateAsync(rule, CancellationToken);

        // Assert
        await Assert.That(result.IsValid).IsFalse();
    }

    [Test]
    public async Task ValidateAsync_TwoTransferAnswers_IsInvalid()
    {
        // Arrange
        SaveRule rule = Valid();

        rule.Actions =
        [
            new RuleAction { Type = RuleActionType.MarkAsTransfer },
            new RuleAction { Type = RuleActionType.MarkNotATransfer }
        ];

        // Act
        ValidationResult result = await _subject.ValidateAsync(rule, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.PropertyName)).Contains(nameof(SaveRule.Actions));
    }

    [Test]
    [Arguments(RuleActionType.AddTag, false)]
    [Arguments(RuleActionType.MarkAsTransfer, true)]
    public async Task ValidateAsync_TagOnTheWrongAction_IsInvalid(RuleActionType type, bool withTag)
    {
        // Arrange
        SaveRule rule = Valid();
        rule.Actions = [new RuleAction { Type = type, ClassificationId = withTag ? TagId : null }];

        // Act
        ValidationResult result = await _subject.ValidateAsync(rule, CancellationToken);

        // Assert
        await Assert.That(result.IsValid).IsFalse();
    }

    [Test]
    [Arguments(RuleActionType.HideClassification, null)]
    [Arguments(RuleActionType.MarkAsTransfer, "TV")]
    public async Task ValidateAsync_BankClassificationOnTheWrongAction_IsInvalid(RuleActionType type,
        string? bankClassification)
    {
        // Arrange
        SaveRule rule = Valid();
        rule.Actions = [new RuleAction { Type = type, BankClassification = bankClassification }];

        // Act
        ValidationResult result = await _subject.ValidateAsync(rule, CancellationToken);

        // Assert
        await Assert.That(result.IsValid).IsFalse();
    }

    [Test]
    public async Task ValidateAsync_HidingABankClassification_IsValid()
    {
        // Arrange
        SaveRule rule = Valid();
        rule.Actions = [new RuleAction { Type = RuleActionType.HideClassification, BankClassification = "TV" }];

        // Act
        ValidationResult result = await _subject.ValidateAsync(rule, CancellationToken);

        // Assert
        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task ValidateAsync_PayBillWithABill_IsValid()
    {
        // Arrange
        SaveRule rule = Valid();
        rule.Actions = [new RuleAction { Type = RuleActionType.PayBill, BillId = Guid.CreateVersion7() }];

        // Act
        ValidationResult result = await _subject.ValidateAsync(rule, CancellationToken);

        // Assert
        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task ValidateAsync_PayBillWithoutABill_IsInvalid()
    {
        // Arrange
        SaveRule rule = Valid();
        rule.Actions = [new RuleAction { Type = RuleActionType.PayBill }];

        // Act
        ValidationResult result = await _subject.ValidateAsync(rule, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.ErrorMessage)).Contains("Choose a bill");
    }

    [Test]
    public async Task ValidateAsync_TwoBills_IsInvalid()
    {
        // Arrange
        SaveRule rule = Valid();

        rule.Actions =
        [
            new RuleAction { Type = RuleActionType.PayBill, BillId = Guid.CreateVersion7() },
            new RuleAction { Type = RuleActionType.PayBill, BillId = Guid.CreateVersion7() }
        ];

        // Act
        ValidationResult result = await _subject.ValidateAsync(rule, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.ErrorMessage)).Contains("A rule can only pay one bill");
    }

    [Test]
    public async Task ValidateAsync_PayDebtWithADebt_IsValid()
    {
        // Arrange
        SaveRule rule = Valid();
        rule.Actions = [new RuleAction { Type = RuleActionType.PayDebt, DebtId = Guid.CreateVersion7() }];

        // Act
        ValidationResult result = await _subject.ValidateAsync(rule, CancellationToken);

        // Assert
        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task ValidateAsync_PayDebtWithoutADebt_IsInvalid()
    {
        // Arrange
        SaveRule rule = Valid();
        rule.Actions = [new RuleAction { Type = RuleActionType.PayDebt }];

        // Act
        ValidationResult result = await _subject.ValidateAsync(rule, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.ErrorMessage)).Contains("Choose a debt");
    }

    [Test]
    public async Task ValidateAsync_TwoDebts_IsInvalid()
    {
        // Arrange
        SaveRule rule = Valid();

        rule.Actions =
        [
            new RuleAction { Type = RuleActionType.PayDebt, DebtId = Guid.CreateVersion7() },
            new RuleAction { Type = RuleActionType.PayDebt, DebtId = Guid.CreateVersion7() }
        ];

        // Act
        ValidationResult result = await _subject.ValidateAsync(rule, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.ErrorMessage))
            .Contains("A rule can only pay off one debt");
    }

    [Test]
    public async Task ValidateAsync_DebtOnAnotherAction_IsInvalid()
    {
        // Arrange
        SaveRule rule = Valid();
        rule.Actions = [new RuleAction { Type = RuleActionType.MarkAsTransfer, DebtId = Guid.CreateVersion7() }];

        // Act
        ValidationResult result = await _subject.ValidateAsync(rule, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.ErrorMessage)).Contains("Only pay debt takes a debt");
    }

    [Test]
    public async Task ValidateAsync_BillOnAnotherAction_IsInvalid()
    {
        // Arrange
        SaveRule rule = Valid();
        rule.Actions[0].BillId = Guid.CreateVersion7();

        // Act
        ValidationResult result = await _subject.ValidateAsync(rule, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.ErrorMessage)).Contains("Only pay bill takes a bill");
    }

    [Test]
    public async Task ValidateAsync_SplitIntoParts_IsValid()
    {
        // Arrange
        SaveRule rule = Valid();
        rule.Actions = [Part(60, TagId), Part(40, null)];

        // Act
        ValidationResult result = await _subject.ValidateAsync(rule, CancellationToken);

        // Assert
        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    [Arguments(60, 30, "The parts must add up to 100%")]
    [Arguments(50, 50, "Give each part its own tag or person")]
    public async Task ValidateAsync_SplitThatDoesntWork_SaysWhy(int first, int second, string error)
    {
        // Arrange, both untagged when they make 100
        SaveRule rule = Valid();
        Guid? secondTag = first + second == 100 ? null : TagId;
        rule.Actions = [Part(first, null), Part(second, secondTag)];

        // Act
        ValidationResult result = await _subject.ValidateAsync(rule, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.ErrorMessage)).IsEquivalentTo([error]);
    }

    [Test]
    public async Task ValidateAsync_OnePart_IsInvalid()
    {
        // Arrange
        SaveRule rule = Valid();
        rule.Actions = [Part(50, null)];

        // Act
        ValidationResult result = await _subject.ValidateAsync(rule, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.ErrorMessage))
            .Contains("Split it into at least two parts");
    }

    [Test]
    public async Task ValidateAsync_BlankOrSecondNote_IsInvalid()
    {
        // Arrange
        SaveRule rule = Valid();

        rule.Actions =
        [
            new RuleAction { Type = RuleActionType.AddNote, Note = " " },
            new RuleAction { Type = RuleActionType.AddNote, Note = "Second" }
        ];

        // Act
        ValidationResult result = await _subject.ValidateAsync(rule, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.ErrorMessage))
            .IsEquivalentTo(["A rule can only give one note", "Write the note"]);
    }

    private static RuleAction Part(decimal percent, Guid? tagId) =>
        new() { Type = RuleActionType.SplitPart, Percent = percent, ClassificationId = tagId };

    private static SaveRule Valid() => new()
    {
        Name = "Groceries",
        Conditions =
        [
            new RuleCondition
            {
                Field = RuleField.Description, Operator = RuleOperator.Contains,
                Value = "GROCER"
            }
        ],
        Actions = [new RuleAction { Type = RuleActionType.AddTag, ClassificationId = TagId }]
    };
}
