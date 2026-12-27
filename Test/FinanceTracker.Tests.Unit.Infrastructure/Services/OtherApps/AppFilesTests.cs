using System.IO.Compression;
using System.Text;
using FinanceTracker.Contracts.OtherApps;
using FinanceTracker.Domain.Common;
using FinanceTracker.Infrastructure.OtherApps;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.OtherApps;

public class AppFilesTests
{
    [Test]
    [Arguments("Date,Description,Amount\n03/12/2026,SHOP,-1.00")]
    [Arguments("hello")]
    public async Task ACsvFromElsewhere_IsRefused(string text)
    {
        // Act
        AppData Read() => AppFiles.Read(Encoding.UTF8.GetBytes(text), null, AppDataSamples.Today);

        // Assert
        await Assert.That(Read).Throws<DomainRuleException>().WithMessage(
            "That isn't an export FinTrack knows. It reads ones from Actual Budget, Firefly III and YNAB.");
    }

    [Test]
    public async Task ADamagedZip_IsRefused()
    {
        // Arrange
        byte[] zip = YnabWriter.Write(AppDataSamples.Full(OtherApp.Ynab));

        // Act
        AppData Read() => AppFiles.Read(zip[..(zip.Length / 2)], null, AppDataSamples.Today);

        // Assert
        await Assert.That(Read).Throws<DomainRuleException>()
            .WithMessage("That zip can't be opened. It might be damaged or have a password.");
    }

    [Test]
    public async Task AZipThatUnzipsToTooMuch_IsRefused()
    {
        // Arrange, nothing but noughts zips to very little
        byte[] zip = AppCsv.Zip(static archive =>
        {
            using Stream entry = archive.CreateEntry("big.csv", CompressionLevel.Fastest).Open();
            byte[] chunk = new byte[1024 * 1024];

            for (long written = 0; written <= AppFiles.MaxUnzipped; written += chunk.Length)
            {
                entry.Write(chunk);
            }
        });

        // Act
        AppData Read() => AppFiles.Read(zip, null, AppDataSamples.Today);

        // Assert
        await Assert.That(Read).Throws<DomainRuleException>()
            .WithMessage("That zip holds more than 100 MB, which is too much to read.");
    }
}
