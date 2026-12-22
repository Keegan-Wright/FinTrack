using System.Net;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Classifications;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Tests.Integration.Http;
using FinanceTracker.Tests.Unit.Shared.Fakers;
using FinanceTracker.Tests.Unit.Shared.Scenarios;

namespace FinanceTracker.Tests.Integration.Api;

public class BulkChangeApiTests : IntegrationTestBase
{
    [Test]
    public async Task AddTags_ByFilter_TagsEveryMatch()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        ApiSession api = ApiFor(user);
        await SeedAsync(user);

        Classification treats = await api.Get<IClassificationService>()
            .AddCustomClassificationAsync(new AddClassifications { Tag = "Treats" }, CancellationToken);

        // Act
        ChangedTransactions changed = await api.Get<IBulkChangesService>().ChangeAsync(new ChangeTransactions
        {
            Filter = new FilterTransactions { SearchTerm = "COFFEE" }, Change = BulkChange.AddTags,
            TagIds = [treats.ClassificationId]
        }, CancellationToken);

        // Assert
        List<Transaction> all = await api.Get<ITransactionsService>()
            .GetAllTransactionsAsync(new FilterTransactions(), CancellationToken).ToListAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That((changed.Changed, changed.Skipped)).IsEqualTo((2, 0));

            await Assert.That(all.Where(static x => x.CustomTags.Contains("Treats")).Select(static x => x.Description))
                .IsEquivalentTo(["COFFEE ONE", "COFFEE TWO"]);
        }
    }

    [Test]
    public async Task Chosen_MarkedAsTransfers_CountsThem()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        await SeedAsync(user);

        // Act
        ChangedTransactions changed = await ApiFor(user).Get<IBulkChangesService>().ChangeAsync(new ChangeTransactions
        {
            TransactionIds = [Scenario.TransactionMappings["one"], Scenario.TransactionMappings["rent"]],
            Change = BulkChange.MarkAsTransfer
        }, CancellationToken);

        // Assert
        await Assert.That(changed.Changed).IsEqualTo(2);
    }

    [Test]
    public async Task Invalid_IsABadRequest()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();

        // Act
        HttpRequestException? exception = await Assert.ThrowsAsync<HttpRequestException>(() =>
            ApiFor(user).Get<IBulkChangesService>().ChangeAsync(
                new ChangeTransactions { Change = BulkChange.AddTags }, CancellationToken));

        // Assert
        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task AnotherUsersTag_ThrowsAsTheServiceDoes()
    {
        // Arrange
        SignedInUser user = await RegisterUserAsync();
        SignedInUser other = await RegisterUserAsync();
        await SeedAsync(user);

        Classification theirs = await ApiFor(other).Get<IClassificationService>()
            .AddCustomClassificationAsync(new AddClassifications { Tag = "Theirs" }, CancellationToken);

        // Act and assert
        await Assert.ThrowsAsync<NotFoundException>(() => ApiFor(user).Get<IBulkChangesService>().ChangeAsync(
            new ChangeTransactions
            {
                TransactionIds = [Scenario.TransactionMappings["one"]], Change = BulkChange.AddTags,
                TagIds = [theirs.ClassificationId]
            }, CancellationToken));
    }

    [Test]
    public async Task AnotherUsersTransactions_AreLeftAsTheyAre()
    {
        // Arrange
        SignedInUser owner = await RegisterUserAsync();
        SignedInUser other = await RegisterUserAsync();
        await SeedAsync(owner);

        // Act
        ChangedTransactions changed = await ApiFor(other).Get<IBulkChangesService>().ChangeAsync(
            new ChangeTransactions
            {
                TransactionIds = [Scenario.TransactionMappings["one"]], Change = BulkChange.MarkAsTransfer
            }, CancellationToken);

        // Assert
        await Assert.That((changed.Changed, changed.Skipped)).IsEqualTo((0, 1));
    }

    /// <summary>
    /// Two coffees and the rent in one account.
    /// </summary>
    private async Task SeedAsync(SignedInUser user) =>
        await Scenario.Do(s => s.BankConnectionScenario.WithConnection("bank", user.Username))
            .Do(s => s.BankAccountScenario.WithAccount("main", "bank"))
            .Do(s => s.TransactionScenario.WithTransaction("one", "main", Details("COFFEE ONE", -3m)))
            .Do(s => s.TransactionScenario.WithTransaction("two", "main", Details("COFFEE TWO", -4m)))
            .Do(s => s.TransactionScenario.WithTransaction("rent", "main", Details("RENT", -900m)));

    private static Domain.OpenBanking.Transactions.TransactionDetails Details(string description, decimal amount) =>
        new TransactionDetailsFaker().Generate() with
        {
            Description = description, Amount = amount, OccurredAt = DateTime.UtcNow.AddDays(-1)
        };
}
