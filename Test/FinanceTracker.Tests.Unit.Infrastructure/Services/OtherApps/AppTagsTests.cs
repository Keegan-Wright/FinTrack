using FinanceTracker.Infrastructure.OtherApps;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.OtherApps;

public class AppTagsTests
{
    [Test]
    [Arguments("Eating out")]
    [Arguments("eating  out ")]
    [Arguments("#Eating-out")]
    public async Task Key_IsTheSameHoweverItsWritten(string name)
    {
        // Act and assert
        await Assert.That(AppTags.Key(name)).IsEqualTo("EATING-OUT");
    }

    [Test]
    public async Task In_FindsTags_NotNumbersOrMiddlesOfWords()
    {
        // Act
        List<string> tags = AppTags.In("order #1234 for a#b #gift and #big-shop");

        // Assert
        await Assert.That(tags).IsEquivalentTo(["gift", "big-shop"]);
    }

    [Test]
    [Arguments("for mum #gift #big", "for mum")]
    [Arguments("#gift", null)]
    [Arguments("order #1234", "order #1234")]
    [Arguments("the #gift shop", "the #gift shop")]
    public async Task WithoutTrailing_KeepsTheRestOfTheNote(string note, string? expected)
    {
        // Act and assert
        await Assert.That(AppTags.WithoutTrailing(note)).IsEqualTo(expected);
    }
}
