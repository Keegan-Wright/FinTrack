using FinanceTracker.Ai.Contracts;
using FinanceTracker.Client.Ai;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace FinanceTracker.Tests.Unit.Client.Ai;

/// <summary>
/// Search offers to ask the AI about what's typed once the user can chat, opening the chat with it typed in.
/// </summary>
[TUnit.Core.Category("AiModule")]
public class AskAiSearchActionTests
{
    [Test]
    [Arguments(true, true, true)]
    [Arguments(true, false, false)]
    [Arguments(false, true, false)]
    public async Task IsAvailable_OnlyOnceTheyCanChat(bool chatEnabled, bool optedIn, bool expected)
    {
        // Arrange
        AskAiSearchAction action = new(StatusOf(new AiStatus { ChatEnabled = chatEnabled, OptedIn = optedIn }));

        // Act and assert
        await Assert.That(await action.IsAvailableAsync()).IsEqualTo(expected);
    }

    [Test]
    public async Task IsAvailable_StatusCantBeFetched_IsNot()
    {
        // Arrange
        IAiService ai = Substitute.For<IAiService>();
        ai.GetStatusAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("Down"));
        AskAiSearchAction action = new(new AiStatusState(ai));

        // Act and assert
        await Assert.That(await action.IsAvailableAsync()).IsFalse();
    }

    [Test]
    public async Task For_SaysWhatItAsks_AndOpensTheChatWithItTypedIn()
    {
        // Arrange
        AskAiSearchAction action = new(StatusOf(new AiStatus()));

        // Act and assert
        using (Assert.Multiple())
        {
            await Assert.That(action.LabelFor("coffee & cake")).IsEqualTo("Ask AI about \"coffee & cake\"");
            await Assert.That(action.HrefFor("coffee & cake")).IsEqualTo("Ai?ask=coffee%20%26%20cake");
        }
    }

    private static AiStatusState StatusOf(AiStatus status)
    {
        IAiService ai = Substitute.For<IAiService>();
        ai.GetStatusAsync(Arg.Any<CancellationToken>()).Returns(status);

        return new AiStatusState(ai);
    }
}
