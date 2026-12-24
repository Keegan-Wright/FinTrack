using FinanceTracker.Infrastructure.Caching;
using FinanceTracker.Tests.Unit.Shared;

namespace FinanceTracker.Tests.Unit.Infrastructure.Caching;

public class UserDataVersionsTests : UnitTestBase
{
    private static readonly Guid FirstUser = Guid.Parse("0196b3c4-7d2e-7a10-8f00-000000000001");
    private static readonly Guid SecondUser = Guid.Parse("0196b3c4-7d2e-7a10-8f00-000000000002");

    private readonly AdjustableTimeProvider _clock = new(new DateTime(2026, 3, 14, 9, 0, 0, DateTimeKind.Utc));

    private readonly UserDataVersions _subject;

    public UserDataVersionsTests() => _subject = new UserDataVersions(_clock);

    [Test]
    public async Task Changed_MovesOnTheUsersStampOnly()
    {
        // Arrange
        string firstBefore = _subject.StampFor([FirstUser]);
        string secondBefore = _subject.StampFor([SecondUser]);

        // Act
        _subject.Changed(FirstUser);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_subject.StampFor([FirstUser])).IsNotEqualTo(firstBefore);
            await Assert.That(_subject.StampFor([SecondUser])).IsEqualTo(secondBefore);
        }
    }

    [Test]
    public async Task Changed_MovesOnAStampOfSeveralOwners()
    {
        // Arrange
        string before = _subject.StampFor([FirstUser, SecondUser]);

        // Act
        _subject.Changed(SecondUser);

        // Assert
        await Assert.That(_subject.StampFor([FirstUser, SecondUser])).IsNotEqualTo(before);
    }

    [Test]
    public async Task ChangedForEveryone_MovesOnEveryStamp()
    {
        // Arrange
        string firstBefore = _subject.StampFor([FirstUser]);
        string secondBefore = _subject.StampFor([SecondUser]);

        // Act
        _subject.ChangedForEveryone();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_subject.StampFor([FirstUser])).IsNotEqualTo(firstBefore);
            await Assert.That(_subject.StampFor([SecondUser])).IsNotEqualTo(secondBefore);
        }
    }

    [Test]
    public async Task StampFor_IgnoresOrderAndRepeats()
    {
        // Arrange
        _subject.Changed(FirstUser);

        // Act
        string inOrder = _subject.StampFor([FirstUser, SecondUser]);
        string reversed = _subject.StampFor([SecondUser, FirstUser, SecondUser]);

        // Assert
        await Assert.That(reversed).IsEqualTo(inOrder);
    }

    [Test]
    public async Task Changed_ForgetsUsersWhoseLastChangeHasSettled()
    {
        // Arrange
        string neverChanged = _subject.StampFor([FirstUser]);
        _subject.Changed(FirstUser);
        _clock.Advance(UserDataVersions.SettledAfter);

        // Act
        _subject.Changed(SecondUser);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_subject.Remembered).IsEqualTo(1);
            await Assert.That(_subject.StampFor([FirstUser])).IsEqualTo(neverChanged);
        }
    }

    [Test]
    public async Task Changed_KeepsUsersChangedWithinTheCacheLifetime()
    {
        // Arrange
        _subject.Changed(FirstUser);
        string changed = _subject.StampFor([FirstUser]);
        _clock.Advance(UserDataVersions.SettledAfter - TimeSpan.FromSeconds(1));

        // Act
        _subject.Changed(SecondUser);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_subject.Remembered).IsEqualTo(2);
            await Assert.That(_subject.StampFor([FirstUser])).IsEqualTo(changed);
        }
    }

    [Test]
    public async Task Changed_NeverGivesAForgottenUserAnOldStampAgain()
    {
        // Arrange
        HashSet<string> earlierStamps = [_subject.StampFor([FirstUser])];

        for (int change = 0; change < 3; change++)
        {
            _subject.Changed(FirstUser);
            earlierStamps.Add(_subject.StampFor([FirstUser]));
        }

        string latest = _subject.StampFor([FirstUser]);
        _clock.Advance(UserDataVersions.SettledAfter);
        _subject.Changed(SecondUser);
        List<string> laterStamps = [];

        // Act
        for (int change = 0; change < 3; change++)
        {
            _subject.Changed(FirstUser);
            laterStamps.Add(_subject.StampFor([FirstUser]));
        }

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_subject.StampFor([FirstUser])).IsNotEqualTo(latest);
            await Assert.That(laterStamps.Any(earlierStamps.Contains)).IsFalse();
        }
    }
}
