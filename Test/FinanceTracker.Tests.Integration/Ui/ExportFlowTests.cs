using System.IO.Compression;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Tests.Integration.Http;
using FinanceTracker.Tests.Unit.Shared.Fakers;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.Playwright;

namespace FinanceTracker.Tests.Integration.Ui;

/// <summary>
/// The files the user can take away. A report as a PDF from the reports page, and a statement and the backup from
/// Your data, each saved by the browser.
/// </summary>
[ParallelLimiter<UiParallelLimit>]
public class ExportFlowTests : UiTestBase
{
    [Test]
    public async Task Report_ByTag_ExportsAsAPdf()
    {
        // Arrange
        SignedInUser user = await WithATransactionAsync();
        IPage page = await OpenAsync(ScreenSize.Desktop, user);
        await GoToAsync(page, "/Reports");

        // Act
        await page.GetByText("By tag", new PageGetByTextOptions { Exact = true }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/Reports/tags$"));
        await WaitUntilLoadedAsync(page);
        await Assertions.Expect(Button(page, "Export PDF")).ToBeEnabledAsync();
        IDownload pdf = await DownloadAsync(page, () => Button(page, "Export PDF").ClickAsync());

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(pdf.SuggestedFilename).StartsWith("fintrack-report-");
            await Assert.That(await StartOfAsync(pdf, 5)).IsEqualTo("%PDF-");
            await Assert.That(BrowserErrors).IsEmpty();
        }
    }

    [Test]
    public async Task YourData_StatementAndBackup_AreSaved()
    {
        // Arrange
        SignedInUser user = await WithATransactionAsync();
        IPage page = await OpenAsync(ScreenSize.Desktop, user);
        await GoToAsync(page, "/YourData");

        // Act
        IDownload statement = await DownloadAsync(page, () => Button(page, "Download statement").ClickAsync());
        IDownload backup = await DownloadAsync(page, () => Button(page, "Download backup").ClickAsync());

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(statement.SuggestedFilename).StartsWith("fintrack-statement-");
            await Assert.That(await StartOfAsync(statement, 5)).IsEqualTo("%PDF-");
            await Assert.That(backup.SuggestedFilename).StartsWith("fintrack-backup-");
            await Assert.That(await StartOfAsync(backup, 2)).IsEqualTo("PK");
            await Assert.That(BrowserErrors).IsEmpty();
        }
    }

    [Test]
    [MethodDataSource(typeof(ScreenSize), nameof(ScreenSize.All))]
    public async Task YourData_LongAccountName_FitsTheScreen(ScreenSize screen)
    {
        // Arrange
        const string accountName = "Placeholder everyday joint current account with a very long name";
        SignedInUser user = await RegisterUserAsync();

        await Scenario.Do(s => s.BankConnectionScenario.WithConnection("bank", user.Username))
            .Do(s => s.BankAccountScenario.WithAccount("current", "bank", (userId, connectionId) =>
                new BankAccount(userId, connectionId, "acc-1", "TRANSACTION", accountName, "GBP")));

        IPage page = await OpenAsync(screen, user);

        // Act
        await GoToAsync(page, "/YourData");

        await Assertions.Expect(page.Locator(".ft-your-data__import").GetByText(accountName).First)
            .ToBeVisibleAsync();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(await WhatScrollsSidewaysAsync(page)).IsEmpty();
            await Assert.That(BrowserErrors).IsEmpty();
        }
    }

    [Test]
    public async Task YourData_ProtectedBackup_IsSavedAndOpensOnlyWithThePassword()
    {
        // Arrange
        const string password = "Placeholder backup password";
        SignedInUser user = await WithATransactionAsync();
        IPage page = await OpenAsync(ScreenSize.Desktop, user);
        await GoToAsync(page, "/YourData");
        // The backup's own, as the emergency pack further down has the same
        await page.GetByText("Protect with a password", new PageGetByTextOptions { Exact = true }).First.ClickAsync();
        await page.GetByLabel("Password", new PageGetByLabelOptions { Exact = true }).First.FillAsync(password);

        await page.GetByLabel("Confirm password", new PageGetByLabelOptions { Exact = true }).First
            .FillAsync(password);

        // Act
        IDownload backup = await DownloadAsync(page, () => Button(page, "Download backup").ClickAsync());

        // Assert
        using ZipArchive zip = ZipFile.OpenRead(await backup.PathAsync());
        ZipArchiveEntry transactions = zip.GetEntry("transactions.json")!;
        using StreamReader reader = new(transactions.Open(password));

        using (Assert.Multiple())
        {
            await Assert.That(transactions.EncryptionMethod).IsEqualTo(ZipEncryptionMethod.Aes256);
            await Assert.That(await reader.ReadToEndAsync(CancellationToken)).Contains("COFFEE SHOP");
            await Assert.That(() => transactions.Open()).Throws<InvalidDataException>();
            await Assert.That(BrowserErrors).IsEmpty();
        }
    }

    [Test]
    public async Task YourData_EmergencyPack_IsSavedAndOpensOnlyWithThePassword()
    {
        // Arrange, the backup's password left off, so the only password fields are the pack's
        const string password = "Placeholder pack password";
        SignedInUser user = await WithATransactionAsync();
        IPage page = await OpenAsync(ScreenSize.Desktop, user);
        await GoToAsync(page, "/YourData");
        await page.GetByLabel("Password", new PageGetByLabelOptions { Exact = true }).FillAsync(password);
        await page.GetByLabel("Confirm password", new PageGetByLabelOptions { Exact = true }).FillAsync(password);

        // Act
        IDownload pack = await DownloadAsync(page, () => Button(page, "Download pack").ClickAsync());

        // Assert, the section now says when it was made
        await page.GetByText("Last made on").WaitForAsync();
        using ZipArchive zip = ZipFile.OpenRead(await pack.PathAsync());
        ZipArchiveEntry pdf = zip.Entries.Single();
        await using Stream opened = pdf.Open(password);
        byte[] start = new byte[5];
        await opened.ReadExactlyAsync(start, CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(pack.SuggestedFilename).StartsWith("fintrack-pack-");
            await Assert.That(pdf.EncryptionMethod).IsEqualTo(ZipEncryptionMethod.Aes256);
            await Assert.That(System.Text.Encoding.ASCII.GetString(start)).IsEqualTo("%PDF-");
            await Assert.That(() => pdf.Open()).Throws<InvalidDataException>();
            await Assert.That(BrowserErrors).IsEmpty();
        }
    }

    private async Task<SignedInUser> WithATransactionAsync()
    {
        SignedInUser user = await RegisterUserAsync();

        await Scenario.Do(s => s.BankConnectionScenario.WithConnection("bank", user.Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.TransactionScenario.WithTransaction("coffee", "main",
                // A bank classification of its own, the tag report has nothing to export without a tag
                new TransactionDetailsFaker().Generate() with
                {
                    Description = "COFFEE SHOP", IsPending = false, OccurredAt = NowFor(user).AddDays(-1),
                    ProviderClassifications = ["Entertainment"]
                }));

        return user;
    }
}
