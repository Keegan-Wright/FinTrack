using System.Text;
using System.Text.Json;
using FinanceTracker.Contracts.OtherApps;
using FinanceTracker.Domain.Rules;
using FinanceTracker.Infrastructure.OtherApps;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.OtherApps;

public class FireflyFileTests
{
    private const string Transactions = """
        user_id,group_id,journal_id,created_at,updated_at,group_title,type,currency_code,amount,foreign_currency_code,foreign_amount,description,date,source_name,source_type,destination_name,destination_type,category,budget,bill,tags,notes
        1,1,1,,,,"Opening balance",GBP,100.000000000000,,,Opening,2026-11-01T00:00:00+00:00,"Initial balance","Initial balance account",Current,"Asset account",,,,,
        1,2,2,,,,Withdrawal,GBP,-12.340000000000,,,CORNER SHOP 12,2026-11-03T00:00:00+00:00,Current,"Asset account","Corner Shop","Expense account",Food,Groceries,,"Data Import on 2026-11-03 @ 22:07,gift,big",milk
        1,3,3,,,Market day,Withdrawal,GBP,-10.000000000000,,,Veg,2026-11-04T00:00:00+00:00,Current,"Asset account",Market,"Expense account",Food,,,,
        1,3,4,,,Market day,Withdrawal,GBP,-20.000000000000,,,Lunch,2026-11-04T00:00:00+00:00,Current,"Asset account",Market,"Expense account","Eating out",,,,
        1,4,5,,,,Transfer,GBP,-50.000000000000,EUR,60.000000000000,To savings,2026-11-05T00:00:00+00:00,Current,"Asset account",Savings,"Asset account",,,,,
        1,5,6,,,,Deposit,GBP,1500.000000000000,,,Wages,2026-11-06T00:00:00+00:00,"Example Ltd","Revenue account",Current,"Asset account",Pay,,,,
        """;

    private const string RuleHeader =
        "user_id,rule_id,row_contains,created_at,updated_at,group_id,group_title,title,description,order,active," +
        "stop_processing,strict,trigger_type,trigger_value,trigger_order,trigger_active,trigger_stop_processing," +
        "action_type,action_value,action_order,action_active,action_stop_processing\n";

    [Test]
    public async Task TheTransactions_ReadOntoTheUsersOwnAccounts()
    {
        // Act
        AppData data = Read(Transactions);

        // Assert
        List<AppTransaction> current = data.Accounts.Single(static x => x.Name == "Current").Transactions;
        AppTransaction arrived = data.Accounts.Single(static x => x.Name == "Savings").Transactions.Single();

        using (Assert.Multiple())
        {
            await Assert.That(data.App).IsEqualTo(OtherApp.Firefly);
            await Assert.That(data.Accounts).Count().IsEqualTo(2);

            await Assert.That(current.Select(static x => (x.Date.Day, x.Description, x.Amount))).IsEquivalentTo(
                [(3, "CORNER SHOP 12", -12.34m), (4, "Market day", -30m), (5, "To savings", -50m), (6, "Wages", 1500m)]);

            await Assert.That(current[0].Tags).IsEquivalentTo(["Food", "Groceries", "gift", "big"]);

            await Assert.That(current[1].Parts).IsEquivalentTo(
                [new AppPart(-10m, "Food", "Veg"), new AppPart(-20m, "Eating out", "Lunch")]);

            await Assert.That((arrived.Amount, arrived.Currency)).IsEqualTo((60m, "EUR"));

            await Assert.That(arrived.TransferAccount).IsEqualTo("Current");
            await Assert.That(data.TransactionsLeftOut.Single().Name).IsEqualTo("1 balance");
        }
    }

    [Test]
    public async Task TheBudgets_ReadTheirLatestMonthlyAmount()
    {
        // Act
        AppData data = Read("""
            user_id,budget_id,name,active,order,start_date,end_date,currency_code,amount
            1,1,Groceries,1,1,2026-11-01,2026-11-30,GBP,200.000000000000
            1,1,Groceries,1,1,2026-12-01,2026-12-31,GBP,250.000000000000
            1,2,Holiday,1,2,2026-01-01,2026-12-31,GBP,900.000000000000
            1,3,Old,,3,2026-12-01,2026-12-31,GBP,10.000000000000
            1,4,Unset,1,4,,,,
            """);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(data.Budgets.Select(static x => (x.Name, x.MonthlyLimit))).IsEquivalentTo(
                [("Groceries", 250m)]);

            await Assert.That(data.BudgetsLeftOut.Select(static x => (x.Name, x.Reason))).IsEquivalentTo(

                [("Holiday", "It isn't a monthly budget"), ("Unset", "It has no amount set")]);
        }
    }

    [Test]
    [Arguments("description_contains", "shop", "Description Contains shop")]
    [Arguments("amount_more", "10", "Amount GreaterThan 9.99")]
    [Arguments("transaction_type", "withdrawal", "Type Equals Debit")]
    [Arguments("source_account_is", "Current", "Account Equals Current, Type Equals Debit")]
    [Arguments("destination_account_is", "Corner Shop", "Description Contains Corner Shop")]
    public async Task ARulesTrigger_ReadsAsFinTracks(string type, string value, string expected)
    {
        // Act
        AppData data = AppFiles.Read(AppCsv.Zip(zip =>
        {
            using (StreamWriter transactions = new(zip.CreateEntry("transactions.csv").Open()))
            {
                transactions.Write(Transactions);
            }

            using StreamWriter rules = new(zip.CreateEntry("rules.csv").Open());
            rules.Write(Rule(type, value));
        }), null, AppDataSamples.Today);

        // Assert
        await Assert.That(string.Join(", ", data.Rules.Single().Conditions.Select(static x =>
            $"{x.Field} {x.Operator} {x.Value}"))).IsEqualTo(expected);
    }

    [Test]
    [Arguments("-description_contains", "shop", "FinTrack's rules can't check that something isn't so")]
    [Arguments("has_attachments", "1", "It checks has attachments, which FinTrack's rules can't")]
    [Arguments("source_account_is", "Current",
        "It's about an account, and the transactions that say which are yours aren't here")]
    public async Task ARuleFinTrackCantHave_IsLeftOutWithWhy(string type, string value, string expected)
    {
        // Act
        AppData data = Read(Rule(type, value));

        // Assert
        await Assert.That(data.RulesLeftOut.Single().Reason).IsEqualTo(expected);
    }

    [Test]
    public async Task ARuleWithItsGroupsNameButNoColumnForIt_StillReads()
    {
        // Arrange, as Firefly III 6.7 writes them
        string rules = Rule("description_contains", "shop").Replace("group_title,", "", StringComparison.Ordinal)
            .Replace("trigger,,,,,,,,,,,", "trigger,,,,,,,,,,", StringComparison.Ordinal)
            .Replace("action,,,,,,,,,,,,,,,,", "action,,,,,,,,,,,,,,,", StringComparison.Ordinal);

        // Act
        AppData data = Read(rules);

        // Assert
        AppRule rule = data.Rules.Single();

        using (Assert.Multiple())
        {
            await Assert.That(rule.Name).IsEqualTo("A rule");
            await Assert.That((rule.IsEnabled, rule.MatchMode)).IsEqualTo((true, RuleMatchMode.All));
        }
    }

    [Test]
    public async Task Written_HasEachTransactionOnce_WithItsCategoryBudgetAndTags()
    {
        // Act
        byte[] zip = FireflyWriter.Write(AppDataSamples.Full(OtherApp.Firefly), AppDataSamples.Today);

        // Assert, the transfer only from the account it left
        string[] lines = YnabFileTests.Text(zip, "transactions.csv").Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        using JsonDocument configuration = JsonDocument.Parse(YnabFileTests.Text(zip, "configuration.json"));

        using (Assert.Multiple())
        {
            await Assert.That(lines).Count().IsEqualTo(6);

            await Assert.That(lines[2]).StartsWith("2026-11-03,-12.34,GBP,EXAMPLE SHOP 123,Everyday,Example Shop," +
                                                   "Groceries,Groceries,Big shop,for the week,");

            await Assert.That(lines[4]).Contains("EXAMPLE MARKET (2 of 2),Everyday,EXAMPLE MARKET,Eating out,Going out,");

            await Assert.That(configuration.RootElement.GetProperty("roles").GetArrayLength())
                .IsEqualTo(lines[0].Split(',').Length);

            await Assert.That(YnabFileTests.Text(zip, "accounts.csv")).Contains("Everyday,GBP,100.00,2026-11-01");

        }
    }

    [Test]
    public async Task WrittenThenRead_IsTheSameBudgetsAndRules()
    {
        // Act
        AppData read = AppFiles.Read(
            FireflyWriter.Write(AppDataSamples.Full(OtherApp.Firefly), AppDataSamples.Today), null,
            AppDataSamples.Today);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(read.Budgets.Select(static x => (x.Name, x.MonthlyLimit))).IsEquivalentTo(
                [("Groceries", 250m), ("Going out", 80m)]);

            await Assert.That(read.Rules.Select(static x => (x.Name, x.MatchMode))).IsEquivalentTo(

            [
                ("Shop", RuleMatchMode.All), ("Either way", RuleMatchMode.All), ("Any of two", RuleMatchMode.Any)
            ]);
        }
    }

    private static string Rule(string type, string value) =>
        $"{RuleHeader}1,1,rule,,,1,Mine,A rule,,1,1,,1,,,,,,,,,,\n" +
        $"1,1,trigger,,,,,,,,,,,{type},{value},1,1,,,,,,\n1,1,action,,,,,,,,,,,,,,,,set_category,Food,1,1,\n";

    private static AppData Read(string text) => AppFiles.Read(Encoding.UTF8.GetBytes(text), null, AppDataSamples.Today);
}
