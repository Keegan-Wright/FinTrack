using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Sharing;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Domain.Assets;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.OpenBanking.Transfers;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Common;
using FinanceTracker.Infrastructure.Notifications;
using FinanceTracker.Infrastructure.OpenBanking.Transfers;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Infrastructure.Transactions;
using FinanceTracker.Tests.Unit.Infrastructure.Services.Sharing;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Fakers;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NotificationKind = FinanceTracker.Domain.Notifications.NotificationKind;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Transactions;

/// <summary>
/// Sam's coffee, lunch and pay on their current account, and Alex's joint account Sam is shared.
/// </summary>
public class BulkChangesServiceTests : InfrastructureTestBase
{
    private const string Sam = "sam";
    private const string Alex = "alex";

    private ServiceProvider _services = null!;
    private Guid _linkId;

    [Before(Test)]
    public async Task SeedAsync()
    {
        List<(Guid UserId, NotificationKind Kind, string Title)> raised = [];
        ServiceCollection services = new();
        services.AddCurrentUser();
        services.AddScoped<INotifier>(sp => new RecordingNotifier(sp.GetRequiredService<ICurrentUser>(), raised));
        services.AddTransferMatching(DbContextFactory);
        _services = services.BuildServiceProvider();

        await Scenario.Do(s => s.UserScenario.WithUser("Sam", "Taylor", "sam@example.test", Sam))
            .Do(s => s.UserScenario.WithUser("Alex", "Smith", "alex@example.test", Alex))
            .Do(s => s.BankConnectionScenario.WithConnection("sam-bank", Sam))
            .Do(s => s.BankAccountScenario.WithAccount("current", "sam-bank", Named("Current")))
            .Do(s => s.TransactionScenario.WithTransaction("coffee", "current", Details("COFFEE", -3m)))
            .Do(s => s.TransactionScenario.WithTransaction("lunch", "current", Details("LUNCH", -8m)))
            .Do(s => s.TransactionScenario.WithTransaction("pay", "current", Details("PAY", 2000m)))
            .Do(s => s.ClassificationScenario.WithClassification("treats", Sam, "Treats"))
            .Do(s => s.ClassificationScenario.WithClassification("alexs", Alex, "Alex's"))
            .Do(s => s.BankConnectionScenario.WithConnection("alex-bank", Alex))
            .Do(s => s.BankAccountScenario.WithAccount("joint", "alex-bank", Named("Joint")))
            .Do(s => s.TransactionScenario.WithTransaction("rent", "joint", Details("RENT", -900m)))
            .Do(s => s.TransactionScenario.WithTransaction("energy", "joint", Details("ENERGY", -90m)));

        InviteOutcome sent = await Sharing(Alex).InviteAsync(new InviteToShare { Who = Sam }, CancellationToken);
        await Sharing(Sam).AcceptAsync(sent.Link!.Id, CancellationToken);
        _linkId = sent.Link.Id;
    }

    [After(Test)]
    public async Task DisposeServicesAsync() => await _services.DisposeAsync();

    [Test]
    public async Task AddTags_Chosen_TagsEach()
    {
        // Act
        ChangedTransactions changed = await ChangeAsync(Sam, new ChangeTransactions
        {
            TransactionIds = [Id("coffee"), Id("lunch")], Change = BulkChange.AddTags, TagIds = [Tag("treats")]
        });

        // Assert
        Dictionary<Guid, BankTransaction> saved = await LoadAsync();

        using (Assert.Multiple())
        {
            await Assert.That((changed.Changed, changed.Skipped)).IsEqualTo((2, 0));
            await Assert.That(saved[Id("coffee")].CustomClassificationIds).Contains(Tag("treats"));
            await Assert.That(saved[Id("lunch")].CustomClassificationIds).Contains(Tag("treats"));
            await Assert.That(saved[Id("pay")].CustomClassificationIds).IsEmpty();
        }
    }

    [Test]
    public async Task AddTags_ByFilter_TagsEveryMatch()
    {
        // Act
        ChangedTransactions changed = await ChangeAsync(Sam, new ChangeTransactions
        {
            Filter = new FilterTransactions { SearchTerm = "LUNCH" }, Change = BulkChange.AddTags,
            TagIds = [Tag("treats")]
        });

        // Assert
        Dictionary<Guid, BankTransaction> saved = await LoadAsync();

        using (Assert.Multiple())
        {
            await Assert.That(changed.Changed).IsEqualTo(1);
            await Assert.That(saved[Id("lunch")].CustomClassificationIds).Contains(Tag("treats"));
            await Assert.That(saved[Id("coffee")].CustomClassificationIds).IsEmpty();
        }
    }

    [Test]
    public async Task AddTags_AnotherPersonsTag_ChangesNothing()
    {
        // Act and assert
        await Assert.ThrowsAsync<NotFoundException>(() => ChangeAsync(Sam, new ChangeTransactions
        {
            TransactionIds = [Id("coffee")], Change = BulkChange.AddTags, TagIds = [Tag("treats"), Tag("alexs")]
        }));

        await Assert.That((await LoadAsync())[Id("coffee")].CustomClassificationIds).IsEmpty();
    }

    [Test]
    public async Task AddTags_AnotherPersonsTransactions_AreLeftAndCounted()
    {
        // Act, the joint account isn't shared with Sam yet
        ChangedTransactions changed = await ChangeAsync(Sam, new ChangeTransactions
        {
            TransactionIds = [Id("coffee"), Id("rent")], Change = BulkChange.AddTags, TagIds = [Tag("treats")]
        });

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That((changed.Changed, changed.Skipped)).IsEqualTo((1, 1));
            await Assert.That((await LoadAsync())[Id("rent")].CustomClassificationIds).IsEmpty();
        }
    }

    [Test]
    public async Task AddTags_SharedWithChanges_TagsThem_AndTheOwnerSeesWhoDid()
    {
        // Arrange
        await ShareJointAsync(ShareMode.AllowChanges);

        // Act
        ChangedTransactions changed = await ChangeAsync(Sam, new ChangeTransactions
        {
            Filter = new FilterTransactions { AccountIds = [Account("joint")] }, Change = BulkChange.AddTags,
            TagIds = [Tag("treats")]
        });

        // Assert
        List<SharingActivityLine> activity = await Sharing(Alex).GetActivityAsync(CancellationToken)
            .ToListAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(changed.Changed).IsEqualTo(2);
            await Assert.That(activity.Select(static x => x.What)).IsEquivalentTo(["changed 2 of your transactions"]);
        }
    }

    [Test]
    public async Task AddTags_SharedToSeeOnly_LeavesThem()
    {
        // Arrange
        await ShareJointAsync(ShareMode.ReadOnly);

        // Act
        ChangedTransactions changed = await ChangeAsync(Sam, new ChangeTransactions
        {
            Filter = new FilterTransactions { AccountIds = [Account("joint")] }, Change = BulkChange.AddTags,
            TagIds = [Tag("treats")]
        });

        // Assert
        await Assert.That((changed.Changed, changed.Skipped)).IsEqualTo((0, 2));
    }

    [Test]
    public async Task RemoveTags_TakesThemOffThoseThatHaveThem()
    {
        // Arrange
        await Scenario.Do(s => s.TransactionScenario.WithCustomClassification("coffee", "treats"));

        // Act
        ChangedTransactions changed = await ChangeAsync(Sam, new ChangeTransactions
        {
            TransactionIds = [Id("coffee"), Id("lunch")], Change = BulkChange.RemoveTags, TagIds = [Tag("treats")]
        });

        // Assert
        BankTransaction coffee = (await LoadAsync())[Id("coffee")];

        using (Assert.Multiple())
        {
            await Assert.That((changed.Changed, changed.Skipped)).IsEqualTo((1, 1));
            await Assert.That(coffee.CustomClassificationIds).IsEmpty();
            await Assert.That(coffee.TagsSetByUser).IsTrue();
        }
    }

    [Test]
    public async Task MarkAsTransfer_ThenNot_RecordsTheUsersAnswer()
    {
        // Act
        await ChangeAsync(Sam, new ChangeTransactions
        {
            TransactionIds = [Id("coffee"), Id("lunch")], Change = BulkChange.MarkAsTransfer
        });

        Dictionary<Guid, BankTransaction> marked = await LoadAsync();

        await ChangeAsync(Sam, new ChangeTransactions
        {
            TransactionIds = [Id("lunch")], Change = BulkChange.MarkNotATransfer
        });

        Dictionary<Guid, BankTransaction> unmarked = await LoadAsync();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(marked[Id("coffee")].Transfer!.Decision).IsEqualTo(TransferDecision.Transfer);
            await Assert.That(marked[Id("lunch")].Transfer!.Decision).IsEqualTo(TransferDecision.Transfer);
            await Assert.That(unmarked[Id("lunch")].Transfer!.Decision).IsEqualTo(TransferDecision.NotATransfer);
            await Assert.That(unmarked[Id("lunch")].Transfer!.Source).IsEqualTo(DecisionSource.User);
        }
    }

    [Test]
    public async Task PayBill_LinksEach_AndNoBillUnlinks()
    {
        // Arrange
        await Scenario.Do(s => s.BillScenario.WithBill("phone", Sam, "current"));

        // Act
        await ChangeAsync(Sam, new ChangeTransactions
        {
            TransactionIds = [Id("coffee"), Id("lunch")], Change = BulkChange.PayBill,
            BillId = Scenario.BillMappings["phone"]
        });

        Dictionary<Guid, BankTransaction> linked = await LoadAsync();
        await ChangeAsync(Sam, new ChangeTransactions { TransactionIds = [Id("lunch")], Change = BulkChange.PayBill });
        Dictionary<Guid, BankTransaction> unlinked = await LoadAsync();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(linked[Id("coffee")].PaysBill(Scenario.BillMappings["phone"])).IsTrue();
            await Assert.That(linked[Id("lunch")].PaysBill(Scenario.BillMappings["phone"])).IsTrue();
            await Assert.That(unlinked[Id("lunch")].BillPayment!.BillId).IsNull();
        }
    }

    [Test]
    public async Task PayBill_OneTheyCantSee_ChangesNothing()
    {
        // Arrange
        await Scenario.Do(s => s.BillScenario.WithBill("alexs-bill", Alex, "joint"));

        // Act and assert
        await Assert.ThrowsAsync<NotFoundException>(() => ChangeAsync(Sam, new ChangeTransactions
        {
            TransactionIds = [Id("coffee")], Change = BulkChange.PayBill,
            BillId = Scenario.BillMappings["alexs-bill"]
        }));
    }

    [Test]
    public async Task PayDebt_LinksEach()
    {
        // Arrange
        await Scenario.Do(s => s.DebtScenario.WithDebt("card", Sam));

        // Act
        ChangedTransactions changed = await ChangeAsync(Sam, new ChangeTransactions
        {
            TransactionIds = [Id("coffee"), Id("lunch")], Change = BulkChange.PayDebt,
            DebtId = Scenario.DebtMappings["card"]
        });

        // Assert
        Dictionary<Guid, BankTransaction> saved = await LoadAsync();

        using (Assert.Multiple())
        {
            await Assert.That(changed.Changed).IsEqualTo(2);
            await Assert.That(saved[Id("coffee")].PaysDebt(Scenario.DebtMappings["card"])).IsTrue();
            await Assert.That(saved[Id("lunch")].PaysDebt(Scenario.DebtMappings["card"])).IsTrue();
        }
    }

    [Test]
    public async Task PayIntoAsset_LinksEach_ButNotToAnAssetTheyCantChange()
    {
        // Arrange
        Guid pension;
        Guid theirs;

        await using (FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken))
        {
            Asset own = new(Scenario.UserMappings[Sam], "Pension", AssetKind.Pension, 40_000m,
                new DateOnly(2026, 1, 1), null);

            Asset other = new(Scenario.UserMappings[Alex], "Home", AssetKind.Property, 250_000m,
                new DateOnly(2026, 1, 1), null);

            context.Assets.AddRange(own, other);
            await context.SaveChangesAsync(CancellationToken);
            pension = own.Id;
            theirs = other.Id;
        }

        // Act
        ChangedTransactions changed = await ChangeAsync(Sam, new ChangeTransactions
        {
            TransactionIds = [Id("coffee"), Id("lunch")], Change = BulkChange.PayIntoAsset, AssetId = pension
        });

        // Assert
        Dictionary<Guid, BankTransaction> saved = await LoadAsync();

        using (Assert.Multiple())
        {
            await Assert.That(changed.Changed).IsEqualTo(2);
            await Assert.That(saved[Id("coffee")].PaysIntoAsset(pension)).IsTrue();
            await Assert.That(saved[Id("lunch")].PaysIntoAsset(pension)).IsTrue();

            await Assert.That(() => ChangeAsync(Sam, new ChangeTransactions
            {
                TransactionIds = [Id("coffee")], Change = BulkChange.PayIntoAsset, AssetId = theirs
            })).Throws<NotFoundException>();
        }
    }

    [Test]
    public async Task PayIntoAsset_AsACost_LinksEachAsACost()
    {
        // Arrange
        Asset car = new(Scenario.UserMappings[Sam], "Car", AssetKind.Vehicle, 8_000m, new DateOnly(2026, 1, 1), null);

        await using (FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken))
        {
            context.Assets.Add(car);
            await context.SaveChangesAsync(CancellationToken);
        }

        // Act
        await ChangeAsync(Sam, new ChangeTransactions
        {
            TransactionIds = [Id("coffee"), Id("lunch")], Change = BulkChange.PayIntoAsset, AssetId = car.Id,
            AssetKind = Contracts.Assets.AssetLinkKind.Cost
        });

        // Assert
        Dictionary<Guid, BankTransaction> saved = await LoadAsync();

        using (Assert.Multiple())
        {
            await Assert.That(saved[Id("coffee")].AssetPayment!.Kind).IsEqualTo(AssetLinkKind.Cost);
            await Assert.That(saved[Id("lunch")].AssetPayment!.Kind).IsEqualTo(AssetLinkKind.Cost);
        }
    }

    [Test]
    public async Task ExpectMoneyBack_EachPaymentsWholeAmount_NotMoneyIn()
    {
        // Act
        ChangedTransactions changed = await ChangeAsync(Sam, new ChangeTransactions
        {
            TransactionIds = [Id("coffee"), Id("lunch"), Id("pay")], Change = BulkChange.ExpectMoneyBack,
            From = " Jo "
        });

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        List<(Guid TransactionId, decimal Amount, string? From)> expected =
            (await context.ExpectedMoney.ToListAsync(CancellationToken))
            .Select(static x => (x.TransactionId, x.Amount, x.From))
            .ToList();

        using (Assert.Multiple())
        {
            await Assert.That((changed.Changed, changed.Skipped)).IsEqualTo((2, 1));

            await Assert.That(expected).IsEquivalentTo([
                (Id("coffee"), 3m, (string?)"Jo"),
                (Id("lunch"), 8m, (string?)"Jo")
            ]);
        }
    }

    [Test]
    public async Task ByFilter_MoreThanTheMost_IsRefused_AndChangesNothing()
    {
        // Arrange
        await Scenario.Do(s => s.TransactionScenario.WithTransactions("current", ChangeTransactions.MaxTransactions));

        // Act and assert
        await Assert.ThrowsAsync<DomainRuleException>(() => ChangeAsync(Sam, new ChangeTransactions
        {
            Filter = new FilterTransactions(), Change = BulkChange.MarkAsTransfer
        }));

        await Assert.That((await LoadAsync())[Id("coffee")].Transfer).IsNull();
    }

    [Test]
    public async Task BelongTo_OnlyTheirOwnChange_EvenWhereTheyCanChangeOthers()
    {
        // Arrange
        await ShareJointAsync(ShareMode.AllowChanges);
        await Scenario.Do(s => s.HouseholdMemberScenario.WithHouseholdMember("partner", Sam));
        Guid partner = Scenario.HouseholdMemberMappings["partner"];

        // Act
        ChangedTransactions changed = await ChangeAsync(Sam, new ChangeTransactions
        {
            TransactionIds = [Id("coffee"), Id("rent")], Change = BulkChange.BelongTo, HouseholdMemberId = partner
        });

        // Assert
        Dictionary<Guid, BankTransaction> saved = await LoadAsync();

        using (Assert.Multiple())
        {
            await Assert.That(changed.Changed).IsEqualTo(1);
            await Assert.That(saved[Id("coffee")].BelongsToHouseholdMemberId).IsEqualTo(partner);
            await Assert.That(saved[Id("coffee")].BelongingSetByUser).IsTrue();
            await Assert.That(saved[Id("rent")].BelongsToHouseholdMemberId).IsNull();
        }
    }

    [Test]
    public async Task BelongTo_SomeoneElsesHouseholdMember_IsNotFound()
    {
        // Arrange
        await Scenario.Do(s => s.HouseholdMemberScenario.WithHouseholdMember("alexs-partner", Alex));

        // Act and assert
        await Assert.That(() => ChangeAsync(Sam, new ChangeTransactions
        {
            TransactionIds = [Id("coffee")], Change = BulkChange.BelongTo,
            HouseholdMemberId = Scenario.HouseholdMemberMappings["alexs-partner"]
        })).Throws<NotFoundException>();
    }

    private Task<ChangedTransactions> ChangeAsync(string username, ChangeTransactions request) =>
        Subject(username).ChangeAsync(request, CancellationToken);

    private Task<LinkShares> ShareJointAsync(ShareMode mode) =>
        Sharing(Alex).ChangeAccountSharesAsync(_linkId, new ChangeAccountShares
        {
            Accounts = [new AccountShareChoice { AccountId = Account("joint"), Mode = mode }]
        }, CancellationToken);

    private async Task<Dictionary<Guid, BankTransaction>> LoadAsync()
    {
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        return await context.BankTransactions.AsNoTracking().ToDictionaryAsync(static x => x.Id, CancellationToken);
    }

    private Guid Id(string transaction) => Scenario.TransactionMappings[transaction];

    private Guid Tag(string tag) => Scenario.ClassificationMappings[tag];

    private Guid Account(string account) => Scenario.AccountMappings[account];

    private static TransactionDetails Details(string description, decimal amount) =>
        new TransactionDetailsFaker().Generate() with
        {
            Description = description, Amount = amount, OccurredAt = DateTime.UtcNow.AddDays(-1)
        };

    private static Func<Guid, Guid, BankAccount> Named(string name) => (userId, connectionId) =>
        new BankAccount(userId, connectionId, $"acc-{name}", "TRANSACTION", name, "GBP", BankAccountKind.Account);

    private BulkChangesService Subject(string username) =>
        new(CurrentUserFor(username), DbContextFactory, NullLogger<BulkChangesService>.Instance, TimeProvider.System,
            new AccountScope(CurrentUserFor(username)),
            new TransferMatchingService(CurrentUserFor(username), DbContextFactory,
                NullLogger<TransferMatchingService>.Instance, TimeProvider.System, TestMetrics.Unobserved),
            _services.GetRequiredService<IServiceScopeFactory>());

    private SharingService Sharing(string username) =>
        SharingTestServices.Build(CurrentUserFor(username), DbContextFactory,
            _services.GetRequiredService<IServiceScopeFactory>());
}
