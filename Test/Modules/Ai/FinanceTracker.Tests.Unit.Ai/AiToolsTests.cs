using System.Text.Json;
using Microsoft.Extensions.AI;

namespace FinanceTracker.Tests.Unit.Ai;

public class AiToolsTests : AiToolTestBase
{
    [Test]
    public async Task Functions_AreTheReadOnlyToolSet()
    {
        // Act
        List<string> names = Tools.Functions.Select(x => x.Name).Order().ToList();

        // Assert
        await Assert.That(names).IsEquivalentTo([
            "compare_periods", "get_balance_history", "get_bills", "get_budgets", "get_one_off_budgets",
                "get_cash_flow_forecast", "get_days",
            "get_debts", "get_events", "get_net_worth", "get_pay", "get_payday_allocation", "get_regular_payments",
                "get_rules", "get_savings_goals",
            "get_spending_breakdown", "get_today", "get_totals", "get_upcoming_payments", "list_accounts",
            "get_yearly_costs", "list_banks", "list_bills", "list_tags", "search_transactions", "get_trends",
            "compare_categories", "get_needs_and_wants", "get_places", "get_inflation", "get_daily_spending",
                "get_health",
            "get_money_owed", "get_unusual_activity", "get_settle_up", "get_asset_costs", "get_net_worth_projection",
            "get_renewals",
            // Save nothing, a draft only fills in a link to the rule editor or the transactions page
            "draft_rule", "draft_saved_view"
        ]);
    }

    [Test]
    public async Task DraftRule_DescribesEachPartOfACondition()
    {
        // Arrange
        AIFunction draftRule = Tools.Functions.Single(static x => x.Name == "draft_rule");

        // Act
        JsonElement condition = draftRule.JsonSchema.GetProperty("properties").GetProperty("conditions")
            .GetProperty("items").GetProperty("properties");

        List<string> undescribed = condition.EnumerateObject()
            .Where(static x => !x.Value.TryGetProperty("description", out _))
            .Select(static x => x.Name)
            .ToList();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(condition.EnumerateObject().Select(static x => x.Name))
                .IsEquivalentTo(["field", "operator", "value", "upTo"]);

            await Assert.That(undescribed).IsEmpty();
        }
    }

    [Test]
    public async Task Functions_EachHaveADescription()
    {
        // Act
        List<string> undescribed = Tools.Functions
            .Where(x => string.IsNullOrWhiteSpace(x.Description))
            .Select(x => x.Name)
            .ToList();

        // Assert
        await Assert.That(undescribed).IsEmpty();
    }

    [Test]
    public async Task Functions_DescribeEveryParameter()
    {
        // Arrange
        List<string> undescribed = [];

        // Act
        foreach (AIFunction function in Tools.Functions)
        {
            if (!function.JsonSchema.TryGetProperty("properties", out JsonElement properties))
            {
                continue;
            }

            foreach (JsonProperty parameter in properties.EnumerateObject())
            {
                if (!parameter.Value.TryGetProperty("description", out _))
                {
                    undescribed.Add($"{function.Name}.{parameter.Name}");
                }
            }
        }

        // Assert
        await Assert.That(undescribed).IsEmpty();
    }

    [Test]
    public async Task Functions_DoNotAskTheModelForServicesOrCancellation()
    {
        // Act
        List<string> parameters = Tools.Functions
            .Where(x => x.JsonSchema.TryGetProperty("properties", out _))
            .SelectMany(x => x.JsonSchema.GetProperty("properties").EnumerateObject().Select(p => p.Name))
            .ToList();

        // Assert
        await Assert.That(parameters).DoesNotContain("cancellationToken");
        await Assert.That(parameters).DoesNotContain("serviceProvider");
    }

    [Test]
    public async Task InvokeAsync_ArgumentItDoesntTake_IsRefusedAndNothingLookedUp()
    {
        // Act, with no services to look anything up with
        JsonElement result = await CallAsync("get_totals", new { shop = "City Rail", from = "2026-06-01" });

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(result.GetProperty("problem").GetString()).Contains("doesn't take shop");
            await Assert.That(result.GetProperty("unknownArguments")[0].GetString()).IsEqualTo("shop");
        }
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    public async Task InvokeAsync_ArgumentItDoesntTakeSentEmpty_IsAnswered(string? text)
    {
        // Act
        JsonElement result = await CallAsync("get_today", new { text });

        // Assert
        await Assert.That(result.TryGetProperty("problem", out _)).IsFalse();
    }

    [Test]
    public async Task InvokeAsync_WithoutServices_Refuses()
    {
        // Arrange
        AIFunction tool = Tool("get_debts");

        // Act
        Func<Task> call = async () => await tool.InvokeAsync(new AIFunctionArguments());

        // Assert
        await Assert.That(call).Throws<InvalidOperationException>();
    }
}
