using System.IO.Compression;
using System.Text;
using FinanceTracker.Contracts.OtherApps;
using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.Rules;
using FinanceTracker.Infrastructure.OtherApps;
using Microsoft.Data.Sqlite;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.OtherApps;

/// <summary>
/// Actual Budget's file, both written and read, and one laid out as a newer Actual writes it.
/// </summary>
public class ActualFileTests
{
    /// <summary>
    /// A budget as a current Actual keeps one. Two groups each with an Other, a merged category and payee, a split,
    /// a deleted transaction, a starting balance and a transfer.
    /// </summary>
    private const string CurrentBudget = """
        ALTER TABLE rules ADD COLUMN conditions_op TEXT DEFAULT 'and';
        CREATE TABLE preferences (id TEXT PRIMARY KEY, value TEXT);
        INSERT INTO accounts (id, name) VALUES ('a1', 'Current'), ('a2', 'Savings');
        INSERT INTO accounts (id, name, tombstone) VALUES ('a3', 'Gone', 1);
        INSERT INTO category_groups (id, name) VALUES ('g1', 'Car'), ('g2', 'House');
        INSERT INTO categories (id, name, cat_group) VALUES
            ('c1', 'Other', 'g1'), ('c2', 'Other', 'g2'), ('c3', 'Groceries', 'g2');
        INSERT INTO category_mapping VALUES ('c1', 'c1'), ('c2', 'c2'), ('c3', 'c3'), ('merged', 'c3');
        INSERT INTO payees (id, name, transfer_acct) VALUES
            ('p1', 'Corner Shop', NULL), ('p2', 'Old Shop', NULL), ('p3', 'Starting Balance', NULL),
            ('t1', '', 'a1'), ('t2', '', 'a2');
        INSERT INTO payee_mapping VALUES ('p1', 'p1'), ('p2', 'p1'), ('p3', 'p3'), ('t1', 't1'), ('t2', 't2');
        INSERT INTO transactions (id, acct, amount, date, description, imported_description, category, notes,
                                  starting_balance_flag, isParent, isChild, parent_id, tombstone, sort_order) VALUES
            ('x0', 'a1', 100000, 20261101, 'p3', NULL, NULL, NULL, 1, 0, 0, NULL, 0, 0),
            ('x1', 'a1', -1234, 20261103, 'p2', 'CORNER SHOP 12', 'merged', 'milk #big-shop', 0, 0, 0, NULL, 0, 1),
            ('x2', 'a1', -3000, 20261104, 'p1', NULL, NULL, NULL, 0, 1, 0, NULL, 0, 2),
            ('x2/a', 'a1', -1000, 20261104, 'p1', NULL, 'c1', 'fuel', 0, 0, 1, 'x2', 0, 2),
            ('x2/b', 'a1', -2000, 20261104, 'p1', NULL, 'c2', NULL, 0, 0, 1, 'x2', 0, 1),
            ('x3', 'a1', -5000, 20261105, 't2', NULL, NULL, NULL, 0, 0, 0, NULL, 0, 3),
            ('x4', 'a1', -700, 20261106, 'p1', NULL, NULL, NULL, 0, 0, 0, NULL, 1, 4),
            ('x5', 'a2', 5000, 20261105, 't1', NULL, NULL, NULL, 0, 0, 0, NULL, 0, 5);
        INSERT INTO zero_budgets (id, month, category, amount, carryover) VALUES
            ('1', 202511, 'c1', 9900, 0), ('2', 202611, 'c3', 20000, 0), ('3', 202612, 'c3', 25000, 0),
            ('4', 202610, 'c2', 5000, 1), ('5', 202612, 'c2', 0, 1);
        INSERT INTO reflect_budgets (id, month, category, amount, carryover) VALUES ('1', 202612, 'c3', 30000, 0);
        """;

    [Test]
    public async Task WrittenThenRead_IsTheSameTransactions()
    {
        // Arrange
        AppData written = AppDataSamples.Full(OtherApp.Actual);

        // Act
        AppData read = AppFiles.Read(ActualWriter.Write(written, AppDataSamples.Today), null, AppDataSamples.Today);

        // Assert
        List<AppTransaction> everyday = read.Accounts.Single(static x => x.Name == "Everyday").Transactions;

        using (Assert.Multiple())
        {
            await Assert.That(read.App).IsEqualTo(OtherApp.Actual);

            await Assert.That(everyday.Select(static x => (x.Date.Day, x.Description, x.Amount))).IsEquivalentTo(
                written.Accounts[0].Transactions.Select(static x => (x.Date.Day, x.Description, x.Amount)));

            await Assert.That(everyday[1].Tags).IsEquivalentTo(["Groceries", "Big-shop"]);
            await Assert.That(everyday[1].Note).IsEqualTo("for the week");

            await Assert.That(everyday[2].Parts.Select(static x => (x.Amount, x.Tag!))).IsEquivalentTo(
                [(-10m, "Groceries"), (-20m, "Going out")]);

            await Assert.That(everyday[3].TransferAccount).IsEqualTo("Savings");
            await Assert.That(read.TransactionsLeftOut.Single().Name).IsEqualTo("1 balance");
        }
    }

    [Test]
    public async Task WrittenThenRead_IsTheSameBudgetsAndRules()
    {
        // Act
        AppData read = AppFiles.Read(ActualWriter.Write(AppDataSamples.Full(OtherApp.Actual), AppDataSamples.Today),
            null, AppDataSamples.Today);

        // Assert, the rule for an amount either way and the one for any of two as two rules each
        using (Assert.Multiple())
        {
            await Assert.That(read.Budgets.Select(static x => (x.Name, x.MonthlyLimit, x.Rollover))).IsEquivalentTo(
                [("Groceries", 250m, RolloverMode.CarryBoth), ("Going out", 80m, RolloverMode.None)]);

            await Assert.That(read.Rules).Count().IsEqualTo(6);
            await Assert.That(read.RulesLeftOut).IsEmpty();
            await Assert.That(read.Rules[0].Name).IsEqualTo("example shop as Groceries");

            await Assert.That(read.Rules[0].Conditions).Contains(
                new AppRuleCondition(RuleField.Amount, RuleOperator.GreaterThan, "5.00"));

            await Assert.That(read.Rules[1].Conditions).IsEquivalentTo(
            [
                new AppRuleCondition(RuleField.Description, RuleOperator.StartsWith, "EXAMPLE LTD"),
                new AppRuleCondition(RuleField.Account, RuleOperator.Equals, "Everyday")
            ]);

            await Assert.That(read.Rules[1].Actions).Contains(new AppRuleAction(RuleActionType.AddNote, "monthly"));
        }
    }

    [Test]
    public async Task ACurrentBudget_ReadsItsTransactions()
    {
        // Act
        AppData data = AppFiles.Read(Zip(CurrentBudget), null, AppDataSamples.Today);

        // Assert
        List<AppTransaction> current = data.Accounts.Single(static x => x.Name == "Current").Transactions;

        using (Assert.Multiple())
        {
            await Assert.That(data.Accounts.Select(static x => x.Name)).IsEquivalentTo(["Current", "Savings"]);
            await Assert.That(current).Count().IsEqualTo(3);
            await Assert.That(current[0].Description).IsEqualTo("CORNER SHOP 12");
            await Assert.That(current[0].Payee).IsEqualTo("Corner Shop");
            await Assert.That(current[0].Tags).IsEquivalentTo(["Groceries", "big-shop"]);
            await Assert.That(current[0].Note).IsEqualTo("milk");

            await Assert.That(current[1].Parts).IsEquivalentTo(
                [new AppPart(-10m, "Other (Car)", "fuel"), new AppPart(-20m, "Other (House)", null)]);

            await Assert.That(current[2].Description).IsEqualTo("Transfer to Savings");
        }
    }

    [Test]
    [Arguments(null, 250, RolloverMode.CarryUnderspend)]
    [Arguments("tracking", 300, RolloverMode.None)]
    public async Task ACurrentBudget_ReadsTheBudgetInUse(string? type, int expected, RolloverMode rollover)
    {
        // Arrange
        string preference = type is null ? "" : $"INSERT INTO preferences VALUES ('budgetType', '{type}');";

        // Act
        AppData data = AppFiles.Read(Zip(CurrentBudget + preference), null, AppDataSamples.Today);

        // Assert, one last given money over a year ago isn't in use
        AppBudget groceries = data.Budgets.Single(static x => x.Name == "Groceries");

        using (Assert.Multiple())
        {
            await Assert.That(groceries.MonthlyLimit).IsEqualTo(expected);
            await Assert.That(groceries.Rollover).IsEqualTo(rollover);
            await Assert.That(data.Budgets.Select(static x => x.Name)).DoesNotContain("Other (Car)");
        }
    }

    [Test]
    [Arguments("""{"op":"is","field":"description","value":"p1"}""", "Description Contains Corner Shop")]
    [Arguments("""{"op":"is","field":"acct","value":"a1"}""", "Account Equals Current")]
    [Arguments("""{"op":"oneOf","field":"imported_description","value":["one","two"]}""",
        "Description Regex ^(?:one|two)$")]
    [Arguments("""{"op":"is","field":"amount","value":-1234}""", "Type Equals Debit, Amount Equals 12.34")]
    [Arguments("""{"op":"isapprox","field":"amount","value":10000}""", "Type Equals Credit, Amount Between 92.50")]
    [Arguments("""{"op":"lt","field":"amount","value":5000,"options":{"outflow":true}}""",
        "Type Equals Debit, Amount LessThan 50.00")]
    public async Task ARulesCondition_ReadsAsFinTracks(string condition, string expected)
    {
        // Act
        AppData data = AppFiles.Read(Zip(CurrentBudget + Rule(condition, SetGroceries)), null, AppDataSamples.Today);

        // Assert
        await Assert.That(string.Join(", ", data.Rules.Single().Conditions.Select(static x =>
            $"{x.Field} {x.Operator} {x.Value}"))).IsEqualTo(expected);
    }

    [Test]
    [Arguments("""{"op":"isNot","field":"description","value":"p1"}""", SetGroceries,
        "FinTrack's rules can't check that something isn't so")]
    [Arguments("""{"op":"contains","field":"notes","value":"x"}""", SetGroceries,
        "It looks at notes, which FinTrack's rules can't")]
    [Arguments("""{"op":"is","field":"description","value":"t2"}""", SetGroceries,
        "It's about a transfer, which FinTrack finds itself")]
    [Arguments("""{"op":"is","field":"description","value":"p1"}""",
        """{"op":"set","field":"description","value":"p2"}""", "All it does is rename the payee")]
    [Arguments("""{"op":"is"}""", SetGroceries, "It checks something FinTrack's rules can't")]
    public async Task ARuleFinTrackCantHave_IsLeftOutWithWhy(string condition, string action, string expected)
    {
        // Act
        AppData data = AppFiles.Read(Zip(CurrentBudget + Rule(condition, action)), null, AppDataSamples.Today);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(data.Rules).IsEmpty();
            await Assert.That(data.RulesLeftOut.Single().Reason).IsEqualTo(expected);
        }
    }

    [Test]
    public async Task ASchedulesRule_IsntMentioned()
    {
        // Arrange
        string rule = Rule("""{"op":"is","field":"description","value":"p1"}""",
            """{"op":"link-schedule","value":"s1"}""");

        // Act
        AppData data = AppFiles.Read(Zip(CurrentBudget + rule), null, AppDataSamples.Today);

        // Assert
        await Assert.That(data.Rules.Count + data.RulesLeftOut.Count).IsEqualTo(0);
    }

    [Test]
    public async Task AFileKeptWithAWriteAheadLog_StillReads()
    {
        // Arrange
        byte[] database = Database(CurrentBudget);
        database[18] = 2;
        database[19] = 2;

        // Act
        AppData data = AppFiles.Read(Zip(("db.sqlite", database)), null, AppDataSamples.Today);

        // Assert
        await Assert.That(data.Accounts).Count().IsEqualTo(2);
    }

    [Test]
    public async Task SomeOtherDatabase_IsRefused()
    {
        // Arrange
        using SqliteConnection connection = MemoryDatabase.Create();
        Run(connection, "CREATE TABLE things (id TEXT);");
        byte[] zip = Zip(("db.sqlite", MemoryDatabase.Save(connection)));

        // Act
        AppData Read() => AppFiles.Read(zip, null, AppDataSamples.Today);

        // Assert
        await Assert.That(Read).Throws<DomainRuleException>();
    }

    [Test]
    public async Task ADamagedDatabase_IsRefused()
    {
        // Arrange, everything after the first page is lost
        byte[] database = Database(CurrentBudget);
        database.AsSpan(4096).Clear();

        // Act
        AppData Read() => AppFiles.Read(Zip(("db.sqlite", database)), null, AppDataSamples.Today);

        // Assert
        await Assert.That(Read).Throws<DomainRuleException>();
    }

    private const string SetGroceries = """{"op":"set","field":"category","value":"c3"}""";

    private static string Rule(string condition, string action) =>
        $"INSERT INTO rules (id, conditions, actions) VALUES ('r1', '[{condition}]', '[{action}]');";

    private static byte[] Zip(string sql) => Zip(("db.sqlite", Database(sql)), ("metadata.json", "{}"u8.ToArray()));

    private static byte[] Zip(params (string Name, byte[] Content)[] files) => AppCsv.Zip(zip =>
    {
        foreach ((string name, byte[] content) in files)
        {
            using Stream entry = zip.CreateEntry($"My-Finances-1a2b3c/{name}", CompressionLevel.Fastest).Open();
            entry.Write(content);
        }
    });

    private static byte[] Database(string sql)
    {
        using SqliteConnection connection = MemoryDatabase.Create();
        Run(connection, ActualSchema.Create);
        Run(connection, sql);

        return MemoryDatabase.Save(connection);
    }

    private static void Run(SqliteConnection connection, string sql)
    {
        using SqliteCommand command = connection.CreateCommand();
#pragma warning disable CA2100 // Written in the tests
        command.CommandText = sql;
#pragma warning restore CA2100
        command.ExecuteNonQuery();
    }
}
