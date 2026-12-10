using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Documents;
using FinanceTracker.Contracts.Exports;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Domain.Identity;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Account.Tokens;
using FinanceTracker.Tests.Integration.Http;
using FinanceTracker.Tests.Unit.Shared.Fakers;
using FinanceTracker.Tests.Unit.Shared.Scenarios;

namespace FinanceTracker.Tests.Integration.Api;

/// <summary>
/// Documents through the API, their files sent as the body and kept encrypted in the session's folder. Each test seeds
/// one settled payment.
/// </summary>
public class DocumentApiTests : IntegrationTestBase
{
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01];

    [Test]
    public async Task Add_ThenRead_GivesTheFileBackAndShowsWhatItIs()
    {
        // Arrange
        SignedInUser user = await SeedShopAsync();
        ApiSession api = ApiFor(user);
        IDocumentsService documents = api.Get<IDocumentsService>();

        // Act
        Document added = await AddAsync(documents, "till receipt £.jpeg", Jpeg, DocumentKind.Warranty);
        List<Document> listed = await documents.GetDocumentsAsync(Shop, CancellationToken);
        byte[] file = await ReadAsync(documents, added.Id);
        Transaction shop = await api.Get<ITransactionsService>().GetTransactionAsync(Shop, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(added.FileName).IsEqualTo("till receipt £.jpg");
            await Assert.That(added.Kind).IsEqualTo(DocumentKind.Warranty);
            await Assert.That(added.ContentType).IsEqualTo("image/jpeg");
            await Assert.That(listed.Select(static x => x.Id)).IsEquivalentTo([added.Id]);
            await Assert.That(file).IsEquivalentTo(Jpeg);
            await Assert.That(shop.DocumentKinds).IsEquivalentTo([DocumentKind.Warranty]);
        }
    }

    [Test]
    public async Task Add_NotADocumentsKind_SaysWhyNot()
    {
        // Arrange
        SignedInUser user = await SeedShopAsync();
        IDocumentsService documents = ApiFor(user).Get<IDocumentsService>();

        // Act
        RuleBrokenException? exception = await Assert.ThrowsAsync<RuleBrokenException>(() =>
            AddAsync(documents, "photo.jpg", "<html><script>alert(1)</script>"u8.ToArray()));

        // Assert
        await Assert.That(exception!.Message)
            .IsEqualTo("A document can be a photo (JPEG, PNG, WebP or HEIC) or a PDF.");
    }

    [Test]
    public async Task Add_TooBig_IsRefused()
    {
        // Arrange
        SignedInUser user = await SeedShopAsync();
        IDocumentsService documents = ApiFor(user).Get<IDocumentsService>();
        byte[] big = new byte[Document.MaxSize + (1024 * 1024)];
        Jpeg.CopyTo(big, 0);

        // Act
        RuleBrokenException? exception =
            await Assert.ThrowsAsync<RuleBrokenException>(() => AddAsync(documents, "big.jpg", big));

        // Assert
        await Assert.That(exception!.Message).IsEqualTo("A document can be up to 10 MB.");
    }

    [Test]
    public async Task SomeoneElse_CantFindTheDocumentOrItsFile()
    {
        // Arrange
        SignedInUser owner = await SeedShopAsync();
        Document added = await AddAsync(ApiFor(owner).Get<IDocumentsService>(), "till.jpg", Jpeg);
        SignedInUser other = await RegisterUserAsync();
        IDocumentsService theirs = ApiFor(other).Get<IDocumentsService>();

        // Act & Assert
        using (Assert.Multiple())
        {
            await Assert.ThrowsAsync<NotFoundException>(() => ReadAsync(theirs, added.Id));
            await Assert.ThrowsAsync<NotFoundException>(() => theirs.GetDocumentsAsync(Shop, CancellationToken));
            await Assert.ThrowsAsync<NotFoundException>(() => AddAsync(theirs, "mine.jpg", Jpeg));
            await Assert.ThrowsAsync<NotFoundException>(() =>
                theirs.DeleteDocumentAsync(added.Id, CancellationToken));
        }
    }

    [Test]
    public async Task DocumentedTransactions_ListsTheTransactionWithItsDocuments()
    {
        // Arrange
        SignedInUser user = await SeedShopAsync();
        IDocumentsService documents = ApiFor(user).Get<IDocumentsService>();
        Document added = await AddAsync(documents, "till.jpg", Jpeg);

        // Act
        List<DocumentedTransaction> documented = await documents.GetDocumentedTransactionsAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(documented.Single().Transaction.TransactionId).IsEqualTo(Shop);
            await Assert.That(documented.Single().Documents.Select(static x => x.Id)).IsEquivalentTo([added.Id]);
        }
    }

    [Test]
    public async Task Backup_WithDocuments_HoldsEachFileAsItWasAdded()
    {
        // Arrange
        SignedInUser user = await SeedShopAsync();
        ApiSession api = ApiFor(user);
        Document added = await AddAsync(api.Get<IDocumentsService>(), "till.jpg", Jpeg);
        using MemoryStream backup = new();

        // Act
        await api.Get<IExportsService>().WriteBackupAsync(new ExportBackup { IncludeDocuments = true }, backup,
            CancellationToken);

        // Assert
        backup.Position = 0;
        using ZipArchive zip = new(backup, ZipArchiveMode.Read);
        await using Stream file = await zip.GetEntry($"documents/{added.Id:N}.jpg")!.OpenAsync(CancellationToken);
        using MemoryStream copy = new();
        await file.CopyToAsync(copy, CancellationToken);
        using (Assert.Multiple())
        {
            await Assert.That(copy.ToArray()).IsEquivalentTo(Jpeg);
            await Assert.That(zip.GetEntry("documents.json")).IsNotNull();
        }
    }

    [Test]
    public async Task ChangeKind_SavesWhatItIs()
    {
        // Arrange
        SignedInUser user = await SeedShopAsync();
        IDocumentsService documents = ApiFor(user).Get<IDocumentsService>();
        Document added = await AddAsync(documents, "chat.jpg", Jpeg);

        // Act
        Document changed = await documents.ChangeDocumentKindAsync(added.Id,
            new ChangeDocumentKind { Kind = DocumentKind.Support }, CancellationToken);
        Document read = await documents.GetDocumentAsync(added.Id, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(changed.Kind).IsEqualTo(DocumentKind.Support);
            await Assert.That(read.Kind).IsEqualTo(DocumentKind.Support);
        }
    }

    [Test]
    public async Task Add_KindThatIsntOne_SaysWhyNot()
    {
        // Arrange
        SignedInUser user = await SeedShopAsync();
        IDocumentsService documents = ApiFor(user).Get<IDocumentsService>();

        // Act & Assert
        await Assert.ThrowsAsync<RuleBrokenException>(() => AddAsync(documents, "a.jpg", Jpeg, (DocumentKind)9));
    }

    [Test]
    public async Task Delete_TakesItAway()
    {
        // Arrange
        SignedInUser user = await SeedShopAsync();
        IDocumentsService documents = ApiFor(user).Get<IDocumentsService>();
        Document added = await AddAsync(documents, "till.jpg", Jpeg);

        // Act
        await documents.DeleteDocumentAsync(added.Id, CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(await documents.GetDocumentsAsync(Shop, CancellationToken)).IsEmpty();
            await Assert.ThrowsAsync<NotFoundException>(() => ReadAsync(documents, added.Id));
        }
    }

    [Test]
    public async Task File_IsADownloadOfItsOwnKind()
    {
        // Arrange
        SignedInUser user = await SeedShopAsync();
        Document added = await AddAsync(ApiFor(user).Get<IDocumentsService>(), "till.jpg", Jpeg);
        string token = await TokenForAsync(user);

        // Act
        using HttpResponseMessage response =
            await SendWithTokenAsync(HttpMethod.Get, $"{ApiRoutes.Documents}/{added.Id}/file", token);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
            await Assert.That(response.Content.Headers.ContentType?.MediaType).IsEqualTo("image/jpeg");
            await Assert.That(response.Content.Headers.ContentDisposition?.DispositionType).IsEqualTo("attachment");
            await Assert.That(response.Headers.TryGetValues("X-Content-Type-Options", out IEnumerable<string>? sniff) &&
                              sniff.Contains("nosniff")).IsTrue();
        }
    }

    [Test]
    public async Task Add_WithAToken_IsForbidden()
    {
        // Arrange
        SignedInUser user = await SeedShopAsync();
        string token = await TokenForAsync(user);

        // Act
        using HttpResponseMessage response = await SendWithTokenAsync(HttpMethod.Post,
            $"{ApiRoutes.Transactions}/{Shop}/documents", token, new ByteArrayContent(Jpeg));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
            await Assert.That(await ApiFor(user).Get<IDocumentsService>().GetDocumentsAsync(Shop, CancellationToken))
                .IsEmpty();
        }
    }

    private Guid Shop => Scenario.TransactionMappings["shop"];

    private async Task<SignedInUser> SeedShopAsync()
    {
        SignedInUser user = await RegisterUserAsync();
        await Scenario.Do(s => s.BankConnectionScenario.WithConnection("bank", user.Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.TransactionScenario.WithTransaction("shop", "main",
                new TransactionDetailsFaker().Generate() with { Amount = -100m, IsPending = false }));
        return user;
    }

    private async Task<Document> AddAsync(IDocumentsService documents, string fileName, byte[] content,
        DocumentKind kind = DocumentKind.Receipt)
    {
        using MemoryStream stream = new(content);
        return await documents.AddDocumentAsync(Shop, kind, fileName, stream, CancellationToken);
    }

    private async Task<byte[]> ReadAsync(IDocumentsService documents, Guid documentId)
    {
        using MemoryStream destination = new();
        await documents.WriteDocumentFileAsync(documentId, destination, CancellationToken);
        return destination.ToArray();
    }

    private async Task<string> TokenForAsync(SignedInUser user)
    {
        IssuedToken issued = PersonalAccessTokenFormat.Issue();
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        context.PersonalAccessTokens.Add(new PersonalAccessToken(user.UserId, "Placeholder script", issued.LookupId,
            issued.SecretHash, null));
        await context.SaveChangesAsync(CancellationToken);
        return issued.Token;
    }

    /// <summary>
    /// Sends a request with only <paramref name="token"/>, no cookie and none of the app's headers.
    /// </summary>
    private async Task<HttpResponseMessage> SendWithTokenAsync(HttpMethod method, string path, string token,
        HttpContent? content = null)
    {
        using FinTrackClient client = CreateClient();
        using HttpRequestMessage request = new(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Content = content;
        HttpResponseMessage response =
            await client.SendAsync(request, HttpCompletionOption.ResponseContentRead, CancellationToken);
        await response.Content.LoadIntoBufferAsync(CancellationToken);
        return response;
    }
}
