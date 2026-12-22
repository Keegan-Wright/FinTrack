using System.Text.Json;
using FinanceTracker.Ai.Chat;
using Microsoft.Extensions.AI;

namespace FinanceTracker.Tests.Unit.Ai;

public class RefusalFinderTests
{
    private const string NoSuchTag = """{"problem":"No tag","tags":["Restaurants"]}""";

    [Test]
    [Arguments("""{"tags":["Eating Out"]}""", NoSuchTag, "Looked for Eating Out, there's no such tag")]
    [Arguments("""{"tags":["restaurants","Food"]}""", NoSuchTag, "Looked for Food, there's no such tag")]
    [Arguments("""{"tags":["Food","Meals"]}""", NoSuchTag, "Looked for Food and Meals, there are no such tags")]
    [Arguments("{}", NoSuchTag, "Looked for a tag that isn't there")]
    [Arguments("""{"accountIds":["x"]}""", """{"problem":"No account","accounts":[]}""",
        "Looked for an account that isn't there")]
    [Arguments("""{"text":"City Rail"}""", """{"problem":"No text","unknownArguments":["text"]}""",
        "Totals can't be looked up by text")]
    [Arguments("""{"banks":["example","Nowhere"]}""", """{"problem":"No bank","banks":["Example Bank"]}""",
        "Looked for Nowhere, there's no such bank")]
    [Arguments("""{"name":"boat"}""", """{"problem":"No one","names":["Car loan"]}""",
        "Looked for boat in totals, it isn't clear which")]
    [Arguments("{}", """{"problem":"Too many days"}""", "Totals couldn't be looked up that way")]
    [Arguments("""{"tags":["Restaurants"]}""", """{"moneyOut":5,"link":"/Reports"}""", null)]
    public async Task Find_SaysWhatWasRefused(string arguments, string result, string? expected)
    {
        // Act and assert
        await Assert.That(Find(new RefusalFinder(), arguments, result)).IsEqualTo(expected);
    }

    [Test]
    public async Task Find_SameTwice_IsFoundOnce()
    {
        // Arrange
        RefusalFinder finder = new();
        Find(finder, """{"tags":["Food"]}""", NoSuchTag);

        // Act and assert
        await Assert.That(Find(finder, """{"tags":["Food"]}""", NoSuchTag)).IsNull();
    }

    private static string? Find(RefusalFinder finder, string arguments, string result)
    {
        finder.Find(new FunctionCallContent("call-1", "get_totals",
            JsonSerializer.Deserialize<Dictionary<string, object?>>(arguments)));

        return finder.Find(new FunctionResultContent("call-1", JsonSerializer.Deserialize<JsonElement>(result)));
    }
}
