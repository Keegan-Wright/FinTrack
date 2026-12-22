using System.IO.Compression;
using System.Net;
using System.Text;
using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.EmergencyPacks;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Tests.Integration.Http;

namespace FinanceTracker.Tests.Integration.Api;

public class EmergencyPackApiTests : IntegrationTestBase
{
    [Test]
    public async Task SaveEmergencyPack_IsReadBackForThatUserOnly()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        SignedInUser other = await RegisterUserAsync();
        IExportsService service = ApiFor(user).Get<IExportsService>();

        // Act
        await service.SaveEmergencyPackAsync(new SaveEmergencyPack
        {
            Notes = "The will is with the solicitor",
            Contacts = [new PackContact { Name = "Jane Doe", Role = "Solicitor", Email = "jane@example.test" }]
        }, CancellationToken);

        EmergencyPack read = await service.GetEmergencyPackAsync(CancellationToken);
        EmergencyPack others = await ApiFor(other).Get<IExportsService>().GetEmergencyPackAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(read.Notes).IsEqualTo("The will is with the solicitor");

            await Assert.That(read.Contacts.Select(static x => (x.Name, x.Role, x.Email)))
                .IsEquivalentTo([("Jane Doe", (string?)"Solicitor", (string?)"jane@example.test")]);

            await Assert.That(others.Contacts).IsEmpty();
            await Assert.That(others.Notes).IsNull();
        }
    }

    [Test]
    public async Task SaveEmergencyPack_ContactWithoutAName_IsRefused()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        IExportsService service = ApiFor(user).Get<IExportsService>();

        // Act
        HttpRequestException? exception = await Assert.ThrowsAsync<HttpRequestException>(() =>
            service.SaveEmergencyPackAsync(new SaveEmergencyPack { Contacts = [new PackContact { Role = "Executor" }] },
                CancellationToken));

        // Assert
        await Assert.That(exception?.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task WriteEmergencyPack_WithAPassword_IsAnEncryptedZipOfThePdf_AndNotesItWasMade()
    {
        // Arrange
        const string password = "Placeholder pack password";
        SignedInUser user = await RegisterUserAsync();
        IExportsService service = ApiFor(user).Get<IExportsService>();
        using MemoryStream download = new();

        // Act
        await service.WriteEmergencyPackAsync(new ExportEmergencyPack { Password = password,
            ConfirmPassword = password },
            download, CancellationToken);

        EmergencyPack read = await service.GetEmergencyPackAsync(CancellationToken);

        // Assert
        download.Position = 0;
        using ZipArchive zip = new(download, ZipArchiveMode.Read);
        ZipArchiveEntry pdf = zip.Entries.Single();
        await using Stream opened = pdf.Open(password);
        byte[] start = new byte[5];
        await opened.ReadExactlyAsync(start, CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(pdf.FullName).IsEqualTo(ExportFileNames.EmergencyPackPdf);
            await Assert.That(pdf.EncryptionMethod).IsEqualTo(ZipEncryptionMethod.Aes256);
            await Assert.That(Encoding.ASCII.GetString(start)).IsEqualTo("%PDF-");
            await Assert.That(read.LastMadeOn).IsNotNull();
            await Assert.That(read.RemindOn).IsEqualTo(read.LastMadeOn!.Value.AddMonths(6));
        }
    }

    [Test]
    public async Task WriteEmergencyPack_PasswordsDontMatch_IsRefused()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        IExportsService service = ApiFor(user).Get<IExportsService>();
        using MemoryStream download = new();

        // Act
        HttpRequestException? exception = await Assert.ThrowsAsync<HttpRequestException>(() =>
            service.WriteEmergencyPackAsync(
                new ExportEmergencyPack { Password = "Placeholder pack password", ConfirmPassword = "Different" },
                download, CancellationToken));

        // Assert
        await Assert.That(exception?.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }
}
