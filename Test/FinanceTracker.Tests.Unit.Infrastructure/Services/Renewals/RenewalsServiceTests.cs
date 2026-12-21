using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Documents;
using FinanceTracker.Contracts.Renewals;
using FinanceTracker.Contracts.Sharing;
using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.Common;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Bills;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Common.Documents;
using FinanceTracker.Infrastructure.Common.Encryption;
using FinanceTracker.Infrastructure.Documents;
using FinanceTracker.Infrastructure.Notifications;
using FinanceTracker.Infrastructure.Renewals;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Tests.Unit.Infrastructure.Services.Sharing;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NotificationKind = FinanceTracker.Domain.Notifications.NotificationKind;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Renewals;

/// <summary>
/// Things to renew by a date, e.g. car insurance. Sam links to Alex, who has a current account and a bill.
/// </summary>
public class RenewalsServiceTests : InfrastructureTestBase
{
    private const string Alex = "alex";
    private const string Sam = "sam";

    private static readonly byte[] Pdf = "%PDF-1.7\nA policy schedule"u8.ToArray();
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);

    private readonly FileEncryptionService _fileEncryption = new(TestEncryptionKeys.Keyring());
    private readonly INotifier _notifier = Substitute.For<INotifier>();
    private string _folder = null!;
    private DocumentFileStore _store = null!;
    private ServiceProvider _services = null!;
    private Guid _linkId;

    [Before(Test)]
    public async Task SeedAsync()
    {
        _folder = Path.Combine(Path.GetTempPath(), $"fintrack-renewals-{Guid.NewGuid():N}");
        _store = new DocumentFileStore(new DocumentStorageSettings(_folder));

        List<(Guid UserId, NotificationKind Kind, string Title)> raised = [];
        ServiceCollection services = new();
        services.AddCurrentUser();
        services.AddScoped<INotifier>(sp => new RecordingNotifier(sp.GetRequiredService<ICurrentUser>(), raised));
        services.AddTransferMatching(DbContextFactory);
        _services = services.BuildServiceProvider();

        await Scenario.Do(s => s.UserScenario.WithUser("Alex", "Smith", "alex@example.test", Alex))
            .Do(s => s.UserScenario.WithUser("Sam", "Taylor", "sam@example.test", Sam))
            .Do(s => s.BankConnectionScenario.WithConnection("alex-bank", Alex))
            .Do(s => s.BankAccountScenario.WithAccount("alex-current", "alex-bank"));

        InviteOutcome sent = await Sharing(Alex).InviteAsync(new InviteToShare { Who = Sam }, CancellationToken);
        await Sharing(Sam).AcceptAsync(sent.Link!.Id, CancellationToken);
        _linkId = sent.Link.Id;
    }

    [After(Test)]
    public async Task TearDownAsync()
    {
        await _services.DisposeAsync();

        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public async Task Add_KeepsItAll_AndListsSoonestFirst()
    {
        // Arrange
        await Renewals(Alex).AddRenewalAsync(new SaveRenewal
        {
            Name = "Passport", Kind = RenewalKind.Passport, RenewsOn = Today.AddYears(4)
        }, CancellationToken);

        // Act
        Renewal added = await Renewals(Alex).AddRenewalAsync(new SaveRenewal
        {
            Name = "Car insurance",
            RenewsOn = Today.AddDays(20),
            Provider = "Example Insurer",
            Reference = "POL-0000",
            Notes = "Both drivers"
        }, CancellationToken);

        List<Renewal> listed = await Renewals(Alex).GetRenewalsAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(listed.Select(static x => x.Name)).IsEquivalentTo(["Car insurance", "Passport"],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);

            await Assert.That((added.Provider, added.Reference, added.Notes))
                .IsEqualTo(("Example Insurer", "POL-0000", "Both drivers"));

            await Assert.That((added.IsDueSoon, added.IsOverdue)).IsEqualTo((true, false));
            await Assert.That(await Renewals(Sam).GetRenewalsAsync(CancellationToken)).IsEmpty();
        }
    }

    [Test]
    public async Task Renew_MovesItOn_KeepsTheOldDate_AndNeverForADayAhead()
    {
        // Arrange
        Renewal added = await Renewals(Alex).AddRenewalAsync(Save("Car insurance", Today.AddDays(5)),
            CancellationToken);

        // Act
        Renewal renewed = await Renewals(Alex).RenewAsync(added.Id, new RenewRenewal { RenewedOn = Today },
            CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(renewed.RenewsOn).IsEqualTo(Today.AddDays(5).AddMonths(12));

            await Assert.That(renewed.History).IsEquivalentTo(
                [new PastRenewal { Due = Today.AddDays(5), RenewedOn = Today }]);

            await Assert.That(() => Renewals(Alex).RenewAsync(added.Id,
                    new RenewRenewal { RenewedOn = Today.AddDays(1) }, CancellationToken))
                .Throws<DomainRuleException>();
        }
    }

    [Test]
    public async Task SharedReadOnly_TheySeeItAndItsFiles_ButCantChangeIt()
    {
        // Arrange
        Renewal added = await Renewals(Alex).AddRenewalAsync(Save("Home insurance", Today.AddDays(60)),
            CancellationToken);

        await AddScheduleAsync(Alex, added.Id);
        await ShareAsync(added.Id, ShareMode.ReadOnly);

        // Act
        Renewal seen = (await Renewals(Sam).GetRenewalsAsync(CancellationToken)).Single();
        List<Document> files = await Documents(Sam).GetRenewalDocumentsAsync(added.Id, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That((seen.SharedBy, seen.CanChange, seen.DocumentCount))
                .IsEqualTo(((string?)"Alex Smith", false, 1));

            await Assert.That(files.Select(static x => (x.FileName, x.CanDelete)))
                .IsEquivalentTo([("schedule.pdf", false)]);

            await Assert.That(() => Renewals(Sam).RenewAsync(added.Id, new RenewRenewal { RenewedOn = Today },
                    CancellationToken))
                .Throws<NotFoundException>();

            await Assert.That(() => AddScheduleAsync(Sam, added.Id)).Throws<NotFoundException>();

            await Assert.That(() => Documents(Sam).DeleteDocumentAsync(files[0].Id, CancellationToken))
                .Throws<NotFoundException>();

            await Assert.That(() => Renewals(Sam).DeleteRenewalAsync(added.Id, CancellationToken))
                .Throws<NotFoundException>();
        }
    }

    [Test]
    public async Task SharedWithChanges_TheyRenewIt_AndAddFiles()
    {
        // Arrange
        Renewal added = await Renewals(Alex).AddRenewalAsync(Save("Home insurance", Today.AddDays(60)),
            CancellationToken);

        await ShareAsync(added.Id, ShareMode.AllowChanges);

        // Act
        await Renewals(Sam).RenewAsync(added.Id, new RenewRenewal { RenewedOn = Today }, CancellationToken);
        await AddScheduleAsync(Sam, added.Id);

        // Assert
        Renewal owned = await Renewals(Alex).GetRenewalAsync(added.Id, CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(owned.History).Count().IsEqualTo(1);
            await Assert.That(owned.DocumentCount).IsEqualTo(1);
        }
    }

    [Test]
    public async Task Delete_TakesItsFilesAndSharesWithIt()
    {
        // Arrange
        Renewal added = await Renewals(Alex).AddRenewalAsync(Save("Car insurance", Today.AddDays(60)),
            CancellationToken);

        Document schedule = await AddScheduleAsync(Alex, added.Id);
        await ShareAsync(added.Id, ShareMode.ReadOnly);

        // Act
        await Renewals(Alex).DeleteRenewalAsync(added.Id, CancellationToken);

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(await context.Documents.AnyAsync(CancellationToken)).IsFalse();
            await Assert.That(await context.Shares.AnyAsync(x => x.ItemId == added.Id, CancellationToken)).IsFalse();
            await Assert.That(() => _store.ReadAsync(schedule.Id, CancellationToken)).ThrowsException();
            await Assert.That(await Renewals(Sam).GetRenewalsAsync(CancellationToken)).IsEmpty();
        }
    }

    [Test]
    public async Task LinkedBill_IsNamed_UnlinkedWhenDeleted_AndOthersBillsArentLinked()
    {
        // Arrange
        Guid billId = await AddBillAsync();

        // Act
        Renewal linked = await Renewals(Alex).AddRenewalAsync(Save("Car insurance", Today.AddDays(60), billId),
            CancellationToken);

        await Bills(Alex).DeleteBillAsync(billId, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That((linked.BillId, linked.BillName)).IsEqualTo(((Guid?)billId, (string?)"Car insurance"));
            await Assert.That((await Renewals(Alex).GetRenewalAsync(linked.Id, CancellationToken)).BillId).IsNull();

            await Assert.That(() => Renewals(Sam).AddRenewalAsync(Save("Car insurance", Today, billId),
                    CancellationToken))
                .Throws<NotFoundException>();
        }
    }

    [Test]
    public async Task Notices_RemindOnceWithinItsDays_ForTheirOwnAndShared()
    {
        // Arrange
        Renewal due = await Renewals(Alex).AddRenewalAsync(Save("Car insurance", Today.AddDays(10)),
            CancellationToken);

        await Renewals(Alex).AddRenewalAsync(Save("Passport", Today.AddDays(200)), CancellationToken);
        await ShareAsync(due.Id, ShareMode.ReadOnly);

        // Act
        await Notices(Alex).NotifyAsync(CancellationToken);
        await Notices(Sam).NotifyAsync(CancellationToken);

        // Assert
        string key = $"renewal:{due.Id:N}:{Today.AddDays(10):yyyyMMdd}";

        using (Assert.Multiple())
        {
            await _notifier.Received(1).NotifyAsync(NotificationKind.RenewalDue, key,
                "Car insurance is due for renewal in 10 days", Arg.Any<string>(), RenewalNotices.RenewalsLink,
                Arg.Any<CancellationToken>());

            await _notifier.Received(1).NotifyAsync(NotificationKind.RenewalDue, key,
                "Alex Smith's Car insurance is due for renewal in 10 days", Arg.Any<string>(),
                RenewalNotices.RenewalsLink, Arg.Any<CancellationToken>());

            await Assert.That(_notifier.ReceivedCalls()).Count().IsEqualTo(2);
        }
    }

    private async Task<Guid> AddBillAsync()
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        Bill bill = new(Scenario.UserMappings[Alex], Scenario.AccountMappings["alex-current"], "Car insurance",
            "EXAMPLE INSURER", BillFrequency.Monthly, 45m, Today, BillSource.Manual);

        context.Bills.Add(bill);
        await context.SaveChangesAsync(CancellationToken);

        return bill.Id;
    }

    private async Task<Document> AddScheduleAsync(string username, Guid renewalId)
    {
        using MemoryStream content = new(Pdf);

        return await Documents(username).AddRenewalDocumentAsync(renewalId, DocumentKind.Other, "schedule.pdf",
            content, CancellationToken);
    }

    private Task<LinkShares> ShareAsync(Guid renewalId, ShareMode mode) =>
        Sharing(Alex).ChangeItemSharesAsync(_linkId, new ChangeItemShares
        {
            Items = [new ItemShareChoice { Kind = SharedItemKind.Renewal, ItemId = renewalId, Mode = mode }]
        }, CancellationToken);

    private static SaveRenewal Save(string name, DateOnly renewsOn, Guid? billId = null) =>
        new() { Name = name, RenewsOn = renewsOn, BillId = billId };

    private RenewalsService Renewals(string username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<RenewalsService>.Instance, TimeProvider.System,
            new AccountScope(CurrentUserFor(username)), _store);

    private DocumentsService Documents(string username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<DocumentsService>.Instance,
            new AccountScope(CurrentUserFor(username)), _fileEncryption, _store, TimeProvider.System);

    private BillsService Bills(string username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<BillsService>.Instance,
            new BillSyncService(CurrentUserFor(username), DbContextFactory, NullLogger<BillSyncService>.Instance,
                TimeProvider.System, TestMetrics.Unobserved), TimeProvider.System,
            new AccountScope(CurrentUserFor(username)));

    private RenewalNotices Notices(string username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<RenewalNotices>.Instance, TimeProvider.System,
            _notifier);

    private SharingService Sharing(string username) =>
        SharingTestServices.Build(CurrentUserFor(username), DbContextFactory,
            _services.GetRequiredService<IServiceScopeFactory>());
}
