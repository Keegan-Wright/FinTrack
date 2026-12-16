using System.Globalization;
using System.Text;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Imports;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Infrastructure.Imports;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Fakers;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.Extensions.Logging.Abstractions;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Imports;

public class ImportsServiceTests : InfrastructureTestBase
{
    private const string Username = "primary";
    private const string OtherUsername = "secondary";

    private static readonly DateTime Now = new(2026, 12, 16, 12, 0, 0, DateTimeKind.Utc);

    [Before(Test)]
    public async Task SeedAsync()
    {
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankConnectionScenario.WithConnection("other-bank", OtherUsername))
            .Do(s => s.BankAccountScenario.WithAccount("current", "bank", (userId, connectionId) =>
                new BankAccount(userId, connectionId, "acc-current", "TRANSACTION", "Current", "GBP")))
            .Do(s => s.BankAccountScenario.WithAccount("card", "bank", (userId, connectionId) =>
                new BankAccount(userId, connectionId, "acc-card", "CREDIT_CARD", "Card", "GBP",
                    BankAccountKind.Card)))
            .Do(s => s.BankAccountScenario.WithAccount("theirs", "other-bank", (userId, connectionId) =>
                new BankAccount(userId, connectionId, "acc-theirs", "TRANSACTION", "Theirs", "GBP")));
    }

    [Test]
    public async Task GetImportAccountsAsync_ListsTheUsersOwnAccountsAndCards()
    {
        // Act
        List<ImportAccount> accounts = await BuildSubject(Username).GetImportAccountsAsync(CancellationToken);

        // Assert
        await Assert.That(accounts.Select(static x => (x.Name, x.IsCard)))
            .IsEquivalentTo([("Card", true), ("Current", false)], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task PreviewImportAsync_AnotherUsersAccount_IsNotFound()
    {
        // Act
        Task Preview() => PreviewAsync("theirs", "Date,Description,Amount\n03/12/2026,SHOP,-1.00");

        // Assert
        await Assert.That(Preview).Throws<NotFoundException>();
    }

    [Test]
    public async Task PreviewImportAsync_AnEmptyFile_IsRefused()
    {
        // Act
        Task Preview() => PreviewAsync("current", "");

        // Assert
        await Assert.That(Preview).Throws<DomainRuleException>().WithMessage("The file is empty.");
    }

    [Test]
    public async Task PreviewImportAsync_AFileTooBig_IsRefused()
    {
        // Arrange
        byte[] content = new byte[FileUploads.MaxSize + 1];

        // Act
        Task Preview() => BuildSubject(Username).PreviewImportAsync(Scenario.AccountMappings["current"], "big.csv",
            new MemoryStream(content), null, CancellationToken);

        // Assert
        await Assert.That(Preview).Throws<DomainRuleException>().WithMessage("A file can be up to 10 MB.");
    }

    [Test]
    public async Task PreviewImportAsync_SaysHowManyTheDaysAndTotals_ShowingOnlyTheFirst()
    {
        // Arrange, a coffee every day from 1 Jan 2026 and one wage
        using CultureScope scope = new("en-GB");
        StringBuilder csv = new("Date,Description,Amount\n");
        DateOnly first = new(2026, 1, 1);

        for (int day = 0; day < 250; day++)
        {
            csv.Append(CultureInfo.InvariantCulture, $"{first.AddDays(day):dd/MM/yyyy},COFFEE SHOP,-2.00\n");
        }

        csv.Append("01/02/2026,EXAMPLE LTD,1500.00\n");
        csv.Append("02/02/2026,BOOK SHOP,twelve\n");

        // Act
        ImportPreview preview = await PreviewAsync("current", csv.ToString());

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(preview.Format).IsEqualTo(ImportFormat.Csv);
            await Assert.That(preview.RowCount).IsEqualTo(251);
            await Assert.That(preview.Rows).Count().IsEqualTo(ImportPreview.MaxRows);
            await Assert.That((preview.From, preview.To)).IsEqualTo(((DateOnly?)first, (DateOnly?)first.AddDays(249)));
            await Assert.That((preview.MoneyIn, preview.MoneyOut)).IsEqualTo((1500.00m, 500.00m));
            await Assert.That(preview.ProblemCount).IsEqualTo(1);
        }
    }

    [Test]
    public async Task PreviewImportAsync_MatchesTransactionsAlreadyInTheAccount()
    {
        // Arrange
        using CultureScope scope = new("en-GB");

        await Scenario.Do(s => s.TransactionScenario.WithTransactions("current",
        [
            Synced("tx-1", "Coffee Shop Ltd", -12.50m, new DateTime(2026, 12, 3, 9, 0, 0, DateTimeKind.Utc)),
            Synced("tx-2", "Something else", -8.00m, new DateTime(2026, 12, 2, 9, 0, 0, DateTimeKind.Utc)),
            Synced("tx-3", "PHONE CO", -20.00m, new DateTime(2026, 11, 20, 9, 0, 0, DateTimeKind.Utc))
        ]));

        string csv = """
            Date,Description,Amount
            03/12/2026,COFFEE SHOP,-12.50
            03/12/2026,BOOK SHOP,-8.00
            30/11/2026,PHONE CO,-20.00
            """;

        // Act
        ImportPreview preview = await PreviewAsync("current", csv);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(preview.Rows.Select(static x => (x.Description, x.Match?.Kind, x.Match?.Description)))
                .IsEquivalentTo(
                [
                    ("COFFEE SHOP", (ImportMatchKind?)ImportMatchKind.Same, "Coffee Shop Ltd"),
                    ("BOOK SHOP", ImportMatchKind.Possible, "Something else"),
                    ("PHONE CO", null, null)
                ]);

            await Assert.That((preview.AlreadyHereCount, preview.PossiblyHereCount)).IsEqualTo((1, 1));
            await Assert.That(preview.LooksReversed).IsFalse();
        }
    }

    [Test]
    public async Task PreviewImportAsync_ACardFileMostlyMoneyIn_LooksReversed()
    {
        // Arrange
        using CultureScope scope = new("en-GB");

        string csv = """
            Date,Description,Amount
            01/12/2026,COFFEE SHOP,3.50
            02/12/2026,BOOK SHOP,12.00
            03/12/2026,FUEL STATION,60.00
            04/12/2026,SUPERMARKET,45.10
            05/12/2026,CINEMA,18.00
            06/12/2026,PAYMENT RECEIVED,-100.00
            """;

        // Act
        ImportPreview preview = await PreviewAsync("card", csv);

        // Assert
        await Assert.That(preview.LooksReversed).IsTrue();
    }

    private static TransactionDetails Synced(string externalId, string description, decimal amount,
        DateTime occurredAt) =>
        new TransactionDetailsFaker().Generate() with
        {
            ExternalId = externalId,
            Description = description,
            Amount = amount,
            OccurredAt = occurredAt,
            Metadata = TransactionMetadata.None
        };

    private Task<ImportPreview> PreviewAsync(string accountName, string content) =>
        BuildSubject(Username).PreviewImportAsync(Scenario.AccountMappings[accountName], "file.csv",
            new MemoryStream(Encoding.UTF8.GetBytes(content)), null, CancellationToken);

    private ImportsService BuildSubject(string username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<ImportsService>.Instance,
            new AccountScope(CurrentUserFor(username)), new FixedTimeProvider(Now, TimeZoneInfo.Utc));
}
