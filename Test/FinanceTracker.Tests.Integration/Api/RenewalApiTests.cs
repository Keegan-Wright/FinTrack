using System.Net;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Documents;
using FinanceTracker.Contracts.Renewals;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Tests.Integration.Http;

namespace FinanceTracker.Tests.Integration.Api;

public class RenewalApiTests : IntegrationTestBase
{
    private static readonly byte[] Pdf = "%PDF-1.7\nA policy schedule"u8.ToArray();

    [Test]
    public async Task AddRenewal_CanBeRenewedGivenFilesChangedAndDeleted()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        DateOnly today = DateOnly.FromDateTime(DateTime.Now);
        ApiSession api = ApiFor(user);
        IRenewalsService service = api.Get<IRenewalsService>();
        IDocumentsService documents = api.Get<IDocumentsService>();

        // Act
        Renewal added = await service.AddRenewalAsync(CarInsurance(today.AddDays(10)), CancellationToken);

        Renewal renewed = await service.RenewAsync(added.Id, new RenewRenewal { RenewedOn = today },
            CancellationToken);

        using MemoryStream content = new(Pdf);

        Document schedule = await documents.AddRenewalDocumentAsync(added.Id, DocumentKind.Other, "schedule.pdf",
            content, CancellationToken);

        List<Document> files = await documents.GetRenewalDocumentsAsync(added.Id, CancellationToken);
        Document read = await documents.GetDocumentAsync(schedule.Id, CancellationToken);

        Renewal updated = await service.UpdateRenewalAsync(added.Id, new SaveRenewal
        {
            Name = "Van insurance", RenewsOn = renewed.RenewsOn, RemindDaysBefore = 14
        }, CancellationToken);

        await service.DeleteRenewalAsync(added.Id, CancellationToken);
        List<Renewal> afterDelete = await service.GetRenewalsAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(renewed.RenewsOn).IsEqualTo(today.AddDays(10).AddMonths(12));
            await Assert.That(renewed.History).Count().IsEqualTo(1);
            await Assert.That(files.Select(static x => x.RenewalId)).IsEquivalentTo([(Guid?)added.Id]);
            await Assert.That((read.TransactionId, read.CanDelete)).IsEqualTo(((Guid?)null, true));

            await Assert.That((updated.Name, updated.RemindDaysBefore, updated.DocumentCount))
                .IsEqualTo(("Van insurance", 14, 1));

            await Assert.That(afterDelete).IsEmpty();
        }
    }

    [Test]
    public async Task AddRenewal_NoName_IsRefused()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        IRenewalsService service = ApiFor(user).Get<IRenewalsService>();

        // Act
        HttpRequestException? exception = await Assert.ThrowsAsync<HttpRequestException>(() =>
            service.AddRenewalAsync(new SaveRenewal { Name = "", RenewsOn = new DateOnly(2027, 1, 1) },
                CancellationToken));

        // Assert
        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task Renew_OnADayAhead_ThrowsAsTheServiceDoes()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        DateOnly today = DateOnly.FromDateTime(DateTime.Now);
        IRenewalsService service = ApiFor(user).Get<IRenewalsService>();
        Renewal added = await service.AddRenewalAsync(CarInsurance(today), CancellationToken);

        // Act and assert
        await Assert.ThrowsAsync<RuleBrokenException>(() =>
            service.RenewAsync(added.Id, new RenewRenewal { RenewedOn = today.AddDays(2) }, CancellationToken));
    }

    [Test]
    public async Task GetRenewal_OfAnotherUser_ThrowsAsTheServiceDoes()
    {
        // Arrange
        SignedInUser owner = await RegisterUserAsync();
        SignedInUser other = await RegisterUserAsync();

        Renewal added = await ApiFor(owner).Get<IRenewalsService>()
            .AddRenewalAsync(CarInsurance(new DateOnly(2027, 1, 1)), CancellationToken);

        IRenewalsService service = ApiFor(other).Get<IRenewalsService>();
        IDocumentsService documents = ApiFor(other).Get<IDocumentsService>();

        // Act and assert
        using (Assert.Multiple())
        {
            await Assert.ThrowsAsync<NotFoundException>(() => service.GetRenewalAsync(added.Id, CancellationToken));

            await Assert.ThrowsAsync<NotFoundException>(() =>
                documents.GetRenewalDocumentsAsync(added.Id, CancellationToken));
        }
    }

    private static SaveRenewal CarInsurance(DateOnly renewsOn) => new()
    {
        Name = "Car insurance", Kind = RenewalKind.Insurance, Provider = "Example Insurer", RenewsOn = renewsOn
    };
}
