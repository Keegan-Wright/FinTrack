using FinanceTracker.Contracts.Classifications;
using FinanceTracker.Contracts.Validation;
using FinanceTracker.Tests.Unit.Shared;
using FluentValidation.Results;

namespace FinanceTracker.Tests.Unit.Infrastructure.Validators;

public class ChangeTagGroupValidatorTests : UnitTestBase
{
    private readonly ChangeTagGroupValidator _subject = new();

    [Test]
    [Arguments(TagGroup.Need)]
    [Arguments(TagGroup.Want)]
    [Arguments(TagGroup.Savings)]
    [Arguments(null)]
    public async Task ValidateAsync_AGroupOrNone_IsValid(TagGroup? group)
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(new ChangeTagGroup { Group = group },
            CancellationToken);

        // Assert
        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task ValidateAsync_AnUnknownGroup_SaysSo()
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(new ChangeTagGroup { Group = (TagGroup)9 },
            CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.ErrorMessage)).IsEquivalentTo(
            ["Choose need, want, savings or none"]);
    }
}
