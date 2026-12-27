using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Bills;
using FinanceTracker.Contracts.Classifications;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Tokens;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Tests.Integration.Http;
using FinanceTracker.Tests.Unit.Shared.Scenarios;

namespace FinanceTracker.Tests.Integration.Auth;

/// <summary>
/// The few changes a token made to make changes can make, and that nothing else is open to it.
/// </summary>
public class TokenChangesTests : IntegrationTestBase
{
    private const string Note = "Placeholder note";

    [Test]
    public async Task TagNoteAndPayABill_WithATokenThatCan_ChangesTheTransaction()
    {
        // Arrange
        SignedInUser user = await SeedAsync("mine");
        ApiSession api = ApiFor(user);
        Guid transactionId = Scenario.TransactionMappings["mine"];

        Classification tag = await api.Get<IClassificationService>()
            .AddCustomClassificationAsync(new AddClassifications { Tag = "Phone" }, CancellationToken);

        Bill bill = await api.Get<IBillsService>().AddBillAsync(NewBill(Scenario.AccountMappings["mine"]),
            CancellationToken);

        string token = await TokenForAsync(user, canMakeChanges: true);

        // Act
        HttpStatusCode tagged = await SendAsync(HttpMethod.Post, $"{ApiRoutes.Classifications}/transactions", token,
            Tagging(transactionId, tag.ClassificationId));

        HttpStatusCode noted = await SendAsync(HttpMethod.Put, $"{ApiRoutes.Transactions}/{transactionId}/note",
            token, new ChangeTransactionNote { Note = Note });

        HttpStatusCode paid = await SendAsync(HttpMethod.Put, $"{ApiRoutes.Bills}/payments/{transactionId}", token,
            new PayBill { BillId = bill.Id });

        // Assert
        Transaction changed = await api.Get<ITransactionsService>()
            .GetTransactionAsync(transactionId, CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That((tagged, noted, paid))
                .IsEqualTo((HttpStatusCode.NoContent, HttpStatusCode.OK, HttpStatusCode.OK));

            await Assert.That(changed.Note).IsEqualTo(Note);
            await Assert.That(changed.Bill?.BillId).IsEqualTo(bill.Id);
            await Assert.That(changed.CustomTags).Contains("Phone");
        }
    }

    [Test]
    public async Task TheSameChanges_WithATokenThatOnlyReads_AreForbidden()
    {
        // Arrange
        SignedInUser user = await SeedAsync("mine");
        Guid transactionId = Scenario.TransactionMappings["mine"];
        string token = await TokenForAsync(user, canMakeChanges: false);

        // Act
        HttpStatusCode[] answers =
        [
            await SendAsync(HttpMethod.Post, $"{ApiRoutes.Classifications}/transactions", token,
                Tagging(transactionId, Guid.NewGuid())),
            await SendAsync(HttpMethod.Put, $"{ApiRoutes.Transactions}/{transactionId}/note", token,
                new ChangeTransactionNote { Note = Note }),
            await SendAsync(HttpMethod.Put, $"{ApiRoutes.Bills}/payments/{transactionId}", token, new PayBill()),
            await SendAsync(HttpMethod.Post, ApiRoutes.Sync, token)
        ];

        // Assert
        await Assert.That(answers.Distinct()).IsEquivalentTo([HttpStatusCode.Forbidden]);
    }

    [Test]
    public async Task EverythingElse_WithATokenThatCanMakeChanges_IsForbidden()
    {
        // Arrange, an admin's, as an admin could do all of these in the app
        SignedInUser admin = await RegisterAdminAsync();
        string token = await TokenForAsync(admin, canMakeChanges: true);
        Guid id = Guid.NewGuid();

        // Act
        HttpStatusCode[] answers =
        [
            await SendAsync(HttpMethod.Post, $"{ApiRoutes.Transactions}/changes", token, new { }),
            await SendAsync(HttpMethod.Post, ApiRoutes.Classifications, token, new { Tag = "New" }),
            await SendAsync(HttpMethod.Delete, $"{ApiRoutes.Classifications}/{id}", token),
            await SendAsync(HttpMethod.Post, ApiRoutes.Bills, token, new { }),
            await SendAsync(HttpMethod.Delete, $"{ApiRoutes.Bills}/{id}", token),
            await SendAsync(HttpMethod.Post, $"{ApiRoutes.AutomationJobs}/SyncAllOpenBankingDetailsAsync/run", token),
            await SendAsync(HttpMethod.Get, ApiRoutes.Tokens, token),
            await SendAsync(HttpMethod.Post, ApiRoutes.Tokens, token, new { Name = "Another" })
        ];

        // Assert
        await Assert.That(answers.Distinct()).IsEquivalentTo([HttpStatusCode.Forbidden]);
    }

    [Test]
    public async Task Note_OnSomeoneElsesTransaction_IsNotFound()
    {
        // Arrange
        await SeedAsync("theirs");
        SignedInUser user = await RegisterUserAsync();
        string token = await TokenForAsync(user, canMakeChanges: true);

        // Act
        HttpStatusCode answer = await SendAsync(HttpMethod.Put,
            $"{ApiRoutes.Transactions}/{Scenario.TransactionMappings["theirs"]}/note", token,
            new ChangeTransactionNote { Note = Note });

        // Assert
        await Assert.That(answer).IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Sync_WithATokenThatCan_IsStarted()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        string token = await TokenForAsync(user, canMakeChanges: true);

        // Act
        HttpStatusCode answer = await SendAsync(HttpMethod.Post, ApiRoutes.Sync, token);

        // Assert
        await Assert.That(answer).IsEqualTo(HttpStatusCode.Accepted);
    }

    private static SaveBill NewBill(Guid accountId) => new()
    {
        Name = "Streaming",
        Payee = "Streamco",
        AccountId = accountId,
        NextDue = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(7),
        ExpectedAmount = 9.99m
    };

    private static AddCustomClassificationsToTransaction Tagging(Guid transactionId, Guid tagId) => new()
    {
        TransactionId = transactionId,
        Classifications = [new SelectedCustomClassification { ClassificationId = tagId }]
    };

    private async Task<SignedInUser> SeedAsync(string name)
    {
        SignedInUser user = await RegisterUserAsync();

        await Scenario.Do(s => s.BankConnectionScenario.WithConnection(name, user.Username))
            .Do(s => s.BankAccountScenario.WithAccount(name, name))
            .Do(s => s.TransactionScenario.WithTransaction(name, name));

        return user;
    }

    private async Task<string> TokenForAsync(SignedInUser user, bool canMakeChanges)
    {
        TokenCreation? creation = await ApiFor(user).Get<ITokensService>().CreateAsync(new CreateToken
        {
            Name = "Placeholder phone", Password = SignedInUser.DefaultPassword, CanMakeChanges = canMakeChanges
        }, CancellationToken);

        return ((TokenCreated)creation!).Token;
    }

    /// <summary>
    /// Sends a request with only <paramref name="token"/>, no cookie and none of the app's headers.
    /// </summary>
    private async Task<HttpStatusCode> SendAsync(HttpMethod method, string path, string token, object? body = null)
    {
        using FinTrackClient client = CreateClient();
        using HttpRequestMessage request = new(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        using HttpResponseMessage response =
            await client.SendAsync(request, HttpCompletionOption.ResponseContentRead, CancellationToken);

        return response.StatusCode;
    }
}
