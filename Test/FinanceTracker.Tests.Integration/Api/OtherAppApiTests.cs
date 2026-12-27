using System.Globalization;
using System.IO.Compression;
using System.Text;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.OtherApps;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Tests.Integration.Http;
using FinanceTracker.Tests.Unit.Shared.Scenarios;

namespace FinanceTracker.Tests.Integration.Api;

/// <summary>
/// Moving to and from other apps through the API, an export from one brought in and taken out for another.
/// </summary>
public class OtherAppApiTests : IntegrationTestBase
{
    [Test]
    public async Task ComingFromYnab_ThenGoingToActual_ThenComingBack_KeepsEverything()
    {
        // Arrange
        SignedInUser user = await SeedAccountAsync("mine");
        SignedInUser other = await SeedAccountAsync("theirs");
        IExportsService exports = ApiFor(user).Get<IExportsService>();

        // Act
        (AppImportPreview preview, AppImportResult came) = await BringAsync(user, "mine", "ynab £.zip", Ynab());
        AppExportSummary summary = await exports.GetAppExportSummaryAsync(OtherApp.Actual, CancellationToken);
        using MemoryStream actual = new();
        await exports.WriteAppExportAsync(OtherApp.Actual, actual, CancellationToken);

        (AppImportPreview back, AppImportResult moved) =
            await BringAsync(other, "theirs", "actual.zip", actual.ToArray());

        // Assert
        List<Transaction> transactions = await TransactionsAsync(other);

        using (Assert.Multiple())
        {
            await Assert.That((preview.App, back.App)).IsEqualTo((OtherApp.Ynab, OtherApp.Actual));
            await Assert.That((came.Added, came.Tags, came.Budgets)).IsEqualTo((2, 2, 1));
            await Assert.That((summary.TransactionCount, summary.BudgetCount)).IsEqualTo((2, 1));
            await Assert.That((moved.Added, moved.Tags, moved.Budgets)).IsEqualTo((2, 2, 1));

            await Assert.That(transactions.Select(static x => x.Amount)).IsEquivalentTo([-10m, -25m]);
        }
    }

    [Test]
    [Arguments(OtherApp.Actual, "db.sqlite")]
    [Arguments(OtherApp.Firefly, "configuration.json")]
    [Arguments(OtherApp.Ynab, "budgets.csv")]
    public async Task TheFileForEachApp_IsAZipWithWhatItTakes(OtherApp app, string expected)
    {
        // Arrange
        SignedInUser user = await SeedAccountAsync("mine");
        await BringAsync(user, "mine", "ynab.zip", Ynab());
        using MemoryStream file = new();

        // Act
        await ApiFor(user).Get<IExportsService>().WriteAppExportAsync(app, file, CancellationToken);

        // Assert
        using ZipArchive zip = new(file, ZipArchiveMode.Read);
        await Assert.That(zip.Entries.Select(static x => x.Name)).Contains(expected);
    }

    [Test]
    public async Task IntoSomeoneElsesAccount_IsNotFound()
    {
        // Arrange
        await SeedAccountAsync("mine");
        SignedInUser other = await RegisterUserAsync();

        // Act & Assert
        await Assert.ThrowsAsync<NotFoundException>(() => BringAsync(other, "mine", "ynab.zip", Ynab()));
    }

    /// <summary>
    /// A YNAB export of two payments on one account, and a budget for one of them.
    /// </summary>
    private static byte[] Ynab()
    {
        DateTime today = DateTime.UtcNow;
        string day = today.AddDays(-20).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string month = today.ToString("MMM yyyy", CultureInfo.InvariantCulture);

        string register = $"""
            "Account","Flag","Date","Payee","Category Group/Category","Category Group","Category","Memo","Outflow","Inflow","Cleared"
            "Holiday","","{day}","Corner Shop","Home: Groceries","Home","Groceries","",£10.00,£0.00,"Cleared"
            "Holiday","","{day}","Book Shop","Fun: Books","Fun","Books","a present",£25.00,£0.00,"Cleared"
            """;

        string plan = $"""
            "Month","Category Group/Category","Category Group","Category","Assigned","Activity","Available"
            "{month}","Home: Groceries","Home","Groceries",£200.00,-£10.00,£190.00
            """;

        using MemoryStream content = new();

        using (ZipArchive zip = new(content, ZipArchiveMode.Create))
        {
            Add(zip, "My plan - Register.csv", register);
            Add(zip, "My plan - Plan.csv", plan);
        }

        return content.ToArray();
    }

    private static void Add(ZipArchive zip, string name, string text)
    {
        using StreamWriter writer = new(zip.CreateEntry(name).Open(), Encoding.UTF8);
        writer.Write(text);
    }

    private async Task<SignedInUser> SeedAccountAsync(string name)
    {
        SignedInUser user = await RegisterUserAsync();

        await Scenario.Do(s => s.BankConnectionScenario.WithConnection(name, user.Username))
            .Do(s => s.BankAccountScenario.WithAccount(name, name));

        return user;
    }

    /// <summary>
    /// Sees what a file holds, then brings it all into one account.
    /// </summary>
    private async Task<(AppImportPreview Preview, AppImportResult Result)> BringAsync(SignedInUser user,
        string account, string fileName, byte[] file)
    {
        IImportsService imports = ApiFor(user).Get<IImportsService>();
        AppImportOptions options = new() { AccountIds = [Scenario.AccountMappings[account]] };
        using MemoryStream looked = new(file);
        AppImportPreview preview = await imports.PreviewAppImportAsync(fileName, looked, options, CancellationToken);
        using MemoryStream brought = new(file);

        return (preview, await imports.ImportFromAppAsync(fileName, brought, options, CancellationToken));
    }

    private async Task<List<Transaction>> TransactionsAsync(SignedInUser user) =>
        await ApiFor(user).Get<ITransactionsService>()
            .GetAllTransactionsAsync(new FilterTransactions(), CancellationToken)
            .ToListAsync(CancellationToken);
}
