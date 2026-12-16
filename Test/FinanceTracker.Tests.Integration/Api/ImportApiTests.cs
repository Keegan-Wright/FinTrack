using System.Text;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Imports;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Tests.Integration.Http;
using FinanceTracker.Tests.Unit.Shared.Scenarios;

namespace FinanceTracker.Tests.Integration.Api;

/// <summary>
/// Import files read through the API, sent as the body with how they read in a header. Nothing is saved.
/// </summary>
public class ImportApiTests : IntegrationTestBase
{
    private const string Statement = """
        When,Amount,Who
        2026-12-03,12.50,COFFEE SHOP
        2026-12-05,-1500.00,EXAMPLE LTD
        """;

    [Test]
    public async Task Accounts_AreTheUsersOwn()
    {
        // Arrange
        SignedInUser user = await SeedAccountAsync();

        // Act
        List<ImportAccount> accounts =
            await ApiFor(user).Get<IImportsService>().GetImportAccountsAsync(CancellationToken);

        // Assert
        await Assert.That(accounts.Select(static x => x.Id)).IsEquivalentTo([Scenario.AccountMappings["main"]]);
    }

    [Test]
    public async Task Preview_WithHowItReads_ReadsByIt()
    {
        // Arrange
        SignedInUser user = await SeedAccountAsync();
        ImportOptions options = new()
        {
            HasHeader = true,
            Date = 0,
            Amount = 1,
            Description = 2,
            DateFormat = "yyyy-MM-dd",
            MoneyOutIsPositive = true
        };

        // Act
        ImportPreview preview = await PreviewAsync(user, "statement £.csv", Statement, options);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(preview.Format).IsEqualTo(ImportFormat.Csv);
            await Assert.That(preview.Rows.Select(static x => (x.Date, x.Description, x.Amount)))
                .IsEquivalentTo(
                [
                    (new DateOnly(2026, 12, 3), "COFFEE SHOP", -12.50m),
                    (new DateOnly(2026, 12, 5), "EXAMPLE LTD", 1500.00m)
                ]);
            await Assert.That(preview.Options!.MoneyOutIsPositive).IsTrue();
        }
    }

    [Test]
    public async Task Preview_WithoutHowItReads_GuessesIt()
    {
        // Arrange
        SignedInUser user = await SeedAccountAsync();

        // Act
        ImportPreview preview = await PreviewAsync(user, "statement.csv", Statement, null);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That((preview.Options!.Date, preview.Options.Amount)).IsEqualTo(((int?)0, (int?)1));
            await Assert.That(preview.RowCount).IsEqualTo(2);
        }
    }

    [Test]
    public async Task Preview_TooBig_IsRefused()
    {
        // Arrange
        SignedInUser user = await SeedAccountAsync();
        string big = new('x', (int)FileUploads.MaxSize + (1024 * 1024));

        // Act
        RuleBrokenException? exception =
            await Assert.ThrowsAsync<RuleBrokenException>(() => PreviewAsync(user, "big.csv", big, null));

        // Assert
        await Assert.That(exception!.Message).IsEqualTo("A file can be up to 10 MB.");
    }

    [Test]
    public async Task Preview_SomeoneElsesAccount_IsNotFound()
    {
        // Arrange
        await SeedAccountAsync();
        SignedInUser other = await RegisterUserAsync();

        // Act & Assert
        await Assert.ThrowsAsync<NotFoundException>(() => PreviewAsync(other, "statement.csv", Statement, null));
    }

    private async Task<SignedInUser> SeedAccountAsync()
    {
        SignedInUser user = await RegisterUserAsync();
        await Scenario.Do(s => s.BankConnectionScenario.WithConnection("bank", user.Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"));
        return user;
    }

    private async Task<ImportPreview> PreviewAsync(SignedInUser user, string fileName, string content,
        ImportOptions? options)
    {
        using MemoryStream stream = new(Encoding.UTF8.GetBytes(content));
        return await ApiFor(user).Get<IImportsService>().PreviewImportAsync(Scenario.AccountMappings["main"],
            fileName, stream, options, CancellationToken);
    }
}
