using System.Text.Json;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Infrastructure.Common.Accounts;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Ai;

public class SavedViewToolsTests : AiToolTestBase
{
    private static readonly AccountInfo Current = Account("Current", "Example Bank");

    private readonly ITransactionsService _transactionsService = Substitute.For<ITransactionsService>();

    public SavedViewToolsTests()
    {
        Services.AddSingleton(_transactionsService);

        _transactionsService.GetTagsForTransactionFiltersAsync(Arg.Any<CancellationToken>())
            .Returns(_ => new[] { "Eating out", "Takeaways" }
                .Select(static x => new TransactionTagFilter { Tag = x })
                .ToAsyncEnumerable());

        HasAccounts(Current);
    }

    [Test]
    public async Task DraftSavedView_LinksToTheTransactionsWithItsFiltersAndName()
    {
        // Act
        JsonElement drafted = await CallAsync("draft_saved_view", new
        {
            name = "Eating out & takeaways",
            period = "last-3-months",
            tags = new[] { "Eating out", "Takeaways" },
            accountIds = new[] { Current.Id }
        });

        // Assert
        string link = drafted.GetProperty("link").GetString()!;
        TransactionFilterLink filters = TransactionFilterLink.Read($"https://example.test{link}");

        using (Assert.Multiple())
        {
            await Assert.That(link).StartsWith("/Transactions?saveAs=Eating%20out%20%26%20takeaways#");
            await Assert.That(filters.Period).IsEqualTo("last-3-months");
            await Assert.That(filters.Tags).IsEquivalentTo(["Eating out", "Takeaways"]);
            await Assert.That(filters.AccountIds).IsEquivalentTo([Current.Id]);
            await Assert.That(drafted.GetProperty("openLabel").GetString()).IsEqualTo("Check and save the view");
            await Assert.That(drafted.GetProperty("note").GetString()).StartsWith("Nothing is saved");
        }
    }

    [Test]
    [Arguments("""{"name":"Food","period":"last-week"}""", "period has to be one of")]
    [Arguments("""{"name":"Food","period":"this-month","from":"2026-01-01"}""", "period can't go with from or to")]
    [Arguments("""{"name":" "}""", "name has to be given")]
    [Arguments("""{"name":"Everything"}""", "A view needs at least one filter")]
    [Arguments("""{"name":"Food","tags":["Groceries"]}""", "Groceries")]
    public async Task DraftSavedView_WhatCantBeAView_IsRefusedSayingWhy(string arguments, string expected)
    {
        // Act
        JsonElement refused = await CallAsync("draft_saved_view", JsonSerializer.Deserialize<JsonElement>(arguments));

        // Assert
        await Assert.That(refused.GetProperty("problem").GetString()).Contains(expected);
    }
}
