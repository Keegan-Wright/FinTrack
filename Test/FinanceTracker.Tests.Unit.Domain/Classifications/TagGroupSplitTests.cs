using FinanceTracker.Domain.Classifications;
using FinanceTracker.Domain.Common;

namespace FinanceTracker.Tests.Unit.Domain.Classifications;

[Category("Domain")]
public class TagGroupSplitTests
{
    private static readonly Guid UserId = Guid.NewGuid();

    [Test]
    public async Task New_Is50To30To20()
    {
        // Act
        TagGroupSplit split = new(UserId);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(split.Needs).IsEqualTo(50);
            await Assert.That(split.Wants).IsEqualTo(30);
            await Assert.That(split.Savings).IsEqualTo(20);
        }
    }

    [Test]
    public async Task Change_AddingUpTo100_KeepsIt()
    {
        // Arrange
        TagGroupSplit split = new(UserId);

        // Act
        split.Change(60, 20, 20);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(split.Needs).IsEqualTo(60);
            await Assert.That(split.Wants).IsEqualTo(20);
            await Assert.That(split.Savings).IsEqualTo(20);
        }
    }

    [Test]
    public async Task Change_AllOnOne_IsAllowed()
    {
        // Arrange
        TagGroupSplit split = new(UserId);

        // Act
        split.Change(0, 0, 100);

        // Assert
        await Assert.That(split.Savings).IsEqualTo(100);
    }

    [Test]
    [Arguments(50, 30, 10)]
    [Arguments(50, 30, 30)]
    public async Task Change_NotAddingUpTo100_IsRefused(int needs, int wants, int savings)
    {
        // Arrange
        TagGroupSplit split = new(UserId);

        // Act and assert
        await Assert.That(() => split.Change(needs, wants, savings)).Throws<DomainRuleException>();
        await Assert.That(split.Needs).IsEqualTo(50);
    }

    [Test]
    [Arguments(-10, 90, 20)]
    [Arguments(120, -10, -10)]
    public async Task Change_AShareOutside0To100_IsRefused(int needs, int wants, int savings)
    {
        // Arrange
        TagGroupSplit split = new(UserId);

        // Act and assert
        await Assert.That(() => split.Change(needs, wants, savings)).Throws<DomainRuleException>();
    }
}
