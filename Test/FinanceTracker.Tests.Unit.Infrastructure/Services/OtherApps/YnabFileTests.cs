using System.IO.Compression;
using System.Text;
using FinanceTracker.Contracts.OtherApps;
using FinanceTracker.Domain.Budgeting;
using FinanceTracker.Infrastructure.OtherApps;
using FinanceTracker.Tests.Unit.Shared;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.OtherApps;

public class YnabFileTests
{
    private const string Register = """
        "Account","Flag","Date","Payee","Category Group/Category","Category Group","Category","Memo","Outflow","Inflow","Cleared"
        "Current","","05/11/2026","Transfer : Savings","","","","",£50.00,£0.00,"Cleared"
        "Current","","04/11/2026","Corner Shop","Home: Groceries","Home","Groceries","Split (1/2) food",£10.00,£0.00,"Cleared"
        "Current","","04/11/2026","Corner Shop","Fun: Eating out","Fun","Eating out","Split (2/2) ",£20.00,£0.00,"Cleared"
        "Current","","03/11/2026","Book Shop","Fun: Books","Fun","Books","a present #gift","£1,012.34",£0.00,"Cleared"
        "Current","","02/11/2026","Example Ltd","Inflow: Ready to Assign","Inflow","Ready to Assign","",£0.00,£1500.00,"Cleared"
        "Current","","01/11/2026","Starting Balance","Inflow: Ready to Assign","Inflow","Ready to Assign","",£0.00,£100.00,"Reconciled"
        "Savings","","05/11/2026","Transfer : Current","","","","",£0.00,£50.00,"Cleared"
        """;

    private const string Plan = """
        "Month","Category Group/Category","Category Group","Category","Assigned","Activity","Available"
        "Nov 2026","Home: Groceries","Home","Groceries",£200.00,-£10.00,£190.00
        "Dec 2026","Home: Groceries","Home","Groceries",£250.00,£0.00,£440.00
        "Dec 2026","Fun: Books","Fun","Books",£0.00,£0.00,£0.00
        "Jan 2027","Home: Groceries","Home","Groceries",£300.00,£0.00,£740.00
        "Dec 2026","Credit Card Payments: Card","Credit Card Payments","Card",£40.00,£0.00,£40.00
        """;

    [Test]
    [Arguments(",")]
    [Arguments("\t")]
    public async Task TheRegister_ReadsItsTransactions(string separator)
    {
        // Arrange
        using CultureScope scope = new("en-GB");
        string register = Register;

        if (separator == "\t")
        {
            register = register.Replace("\",\"", "\"\t\"", StringComparison.Ordinal)
                .Replace("\",£", "\"\t£", StringComparison.Ordinal)
                .Replace("\",\"£", "\"\t\"£", StringComparison.Ordinal)
                .Replace(",£", "\t£", StringComparison.Ordinal)
                .Replace(",\"", "\t\"", StringComparison.Ordinal);
        }

        // Act
        AppData data = Read(register);

        // Assert, oldest first
        List<AppTransaction> current = data.Accounts.Single(static x => x.Name == "Current").Transactions;

        using (Assert.Multiple())
        {
            await Assert.That(data.App).IsEqualTo(OtherApp.Ynab);
            await Assert.That(data.DateFormat).IsEqualTo("dd/MM/yyyy");
            await Assert.That(data.DateFormats).Contains("MM/dd/yyyy");

            await Assert.That(current.Select(static x => (x.Date.Day, x.Description, x.Amount))).IsEquivalentTo(
            [
                (2, "Example Ltd", 1500m), (3, "Book Shop", -1012.34m), (4, "Corner Shop", -30m),
                (5, "Transfer to Savings", -50m)
            ]);

            await Assert.That(current[0].Tags).IsEmpty();

            await Assert.That(current[1].Tags).IsEquivalentTo(["Books", "gift"]);
            await Assert.That(current[1].Note).IsEqualTo("a present");

            await Assert.That(current[2].Parts).IsEquivalentTo(
                [new AppPart(-10m, "Groceries", "food"), new AppPart(-20m, "Eating out", null)]);

            await Assert.That(data.TransactionsLeftOut.Single().Name).IsEqualTo("1 balance");

        }
    }

    [Test]
    public async Task TheRegister_ReadsWithTheDayFormatChosen()
    {
        // Act
        AppData data = AppFiles.Read(Encoding.UTF8.GetBytes(Register), "MM/dd/yyyy", AppDataSamples.Today);

        // Assert
        await Assert.That(data.Accounts[0].Transactions[0].Date).IsEqualTo(new DateOnly(2026, 2, 11));
    }

    [Test]
    public async Task ThePlan_ReadsWhatEachCategoryWasLastGiven()
    {
        // Act
        AppData data = Read(Plan);

        // Assert
        AppBudget budget = data.Budgets.Single();

        using (Assert.Multiple())
        {
            await Assert.That((budget.Name, budget.MonthlyLimit)).IsEqualTo(("Groceries", 250m));
            await Assert.That(budget.Rollover).IsEqualTo(RolloverMode.CarryUnderspend);
            await Assert.That(budget.Limits[0].From).IsEqualTo(new DateOnly(2026, 12, 1));
        }
    }

    [Test]
    public async Task Written_IsAFileForEachAccount_WithTagsInTheMemo()
    {
        // Act
        byte[] zip = YnabWriter.Write(AppDataSamples.Full(OtherApp.Ynab));

        // Assert
        string everyday = Text(zip, "accounts/Everyday.csv");

        using (Assert.Multiple())
        {
            await Assert.That(everyday).StartsWith("Date,Payee,Memo,Outflow,Inflow\r\n" +
                                                   "2026-11-02,Starting Balance,,,100.00\r\n");

            await Assert.That(everyday).Contains(

                "2026-11-03,Example Shop,for the week #Groceries #Big-shop,12.34,\r\n");

            await Assert.That(everyday).Contains("2026-11-05,Transfer : Savings,,50.00,\r\n");

            await Assert.That(Text(zip, "budgets.csv")).Contains("Going out,\"Eating out, Cinema\",80.00");

            await Assert.That(Text(zip, "rules.csv")).Contains(
                "Shop,description contains example shop and amount is over 5.00 and money out,tag as Groceries");
        }
    }

    private static AppData Read(string text) => AppFiles.Read(Encoding.UTF8.GetBytes(text), null, AppDataSamples.Today);

    internal static string Text(byte[] zip, string name)
    {
        using ZipArchive archive = new(new MemoryStream(zip), ZipArchiveMode.Read);
        using StreamReader reader = new(archive.GetEntry(name)!.Open());

        return reader.ReadToEnd();
    }
}
