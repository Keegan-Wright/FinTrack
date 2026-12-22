using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Household;
using FinanceTracker.Contracts.HouseholdMember;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.HouseholdMembers;
using FinanceTracker.Infrastructure.OpenBanking.Transfers;
using FinanceTracker.Infrastructure.Sharing;
using FinanceTracker.Tests.Unit.Shared;
using FinanceTracker.Tests.Unit.Shared.Fakers;
using FinanceTracker.Tests.Unit.Shared.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using HouseholdMember = FinanceTracker.Contracts.HouseholdMember.HouseholdMember;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.HouseholdMembers;

public class HouseholdMemberServiceTests : InfrastructureTestBase
{
    private const string Username = "primary";
    private const string OtherUsername = "secondary";
    private const string PartnerUsername = "partner";

    private readonly IAccountScope _accountScope = Substitute.For<IAccountScope>();

    [Test]
    public async Task AddHouseholdMemberAsync_PersistsForCurrentUserAndReturnsMapped()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username));
        HouseholdMemberService subject = BuildSubject();

        // Act
        HouseholdMember added = await subject.AddHouseholdMemberAsync(new AddHouseholdMember
        {
            FirstName = "Jane",
            LastName = "Doe",
            MonthlyIncome = 1200
        }, CancellationToken);

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        Domain.Household.HouseholdMember persisted = await context.HouseholdMembers.SingleAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(added.FirstName).IsEqualTo("Jane");
            await Assert.That(added.LastName).IsEqualTo("Doe");
            await Assert.That(added.MonthlyIncome).IsEqualTo(1200m);
            await Assert.That(persisted.UserId).IsEqualTo(Scenario.UserMappings[Username]);
        }
    }

    [Test]
    public async Task AddHouseholdMemberAsync_NegativeIncome_ThrowsAndPersistsNothing()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username));
        HouseholdMemberService subject = BuildSubject();

        // Act
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => subject.AddHouseholdMemberAsync(
            new AddHouseholdMember { FirstName = "Jane", LastName = "Doe", MonthlyIncome = -1 }, CancellationToken));

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        await Assert.That(await context.HouseholdMembers.CountAsync(CancellationToken)).IsEqualTo(0);
    }

    [Test]
    public async Task GetHouseholdMembersAsync_ReturnsOnlyCurrentUsersMembers()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.HouseholdMemberScenario.WithHouseholdMember("partner", Username, userId =>
                new Domain.Household.HouseholdMember(userId, "Jane", "Doe", null)))
            .Do(s => s.HouseholdMemberScenario.WithHouseholdMember("theirs", OtherUsername, userId =>
                new Domain.Household.HouseholdMember(userId, "Other", "User", 15)));

        HouseholdMemberService subject = BuildSubject();

        // Act
        List<HouseholdMember> members = await subject.GetHouseholdMembersAsync(CancellationToken)
            .ToListAsync(CancellationToken);

        // Assert
        HouseholdMember member = members.Single();

        using (Assert.Multiple())
        {
            await Assert.That(member.FirstName).IsEqualTo("Jane");
            await Assert.That(member.LastName).IsEqualTo("Doe");
            await Assert.That(member.MonthlyIncome).IsNull();
        }
    }

    [Test]
    public async Task GetHouseholdMembersAsync_WhenUserHasNoMembers_ReturnsEmpty()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username));
        HouseholdMemberService subject = BuildSubject();

        // Act
        List<HouseholdMember> members = await subject.GetHouseholdMembersAsync(CancellationToken)
            .ToListAsync(CancellationToken);

        // Assert
        await Assert.That(members.Count).IsEqualTo(0);
    }

    [Test]
    public async Task UpdateHouseholdMemberAsync_WhenOwned_SavesTheNameAndIncome()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.HouseholdMemberScenario.WithHouseholdMember("partner", Username, userId =>
                new Domain.Household.HouseholdMember(userId, "Jane", "Doe", 1000)));

        HouseholdMemberService subject = BuildSubject();
        Guid id = Scenario.HouseholdMemberMappings["partner"];

        // Act
        HouseholdMember updated = await subject.UpdateHouseholdMemberAsync(id,
            new UpdateHouseholdMember { FirstName = "Janet", LastName = "Smith", MonthlyIncome = 1500 },
            CancellationToken);

        // Assert
        HouseholdMember stored = (await subject.GetHouseholdMembersAsync(CancellationToken)
            .ToListAsync(CancellationToken)).Single();

        using (Assert.Multiple())
        {
            await Assert.That(updated.FirstName).IsEqualTo("Janet");
            await Assert.That(stored.LastName).IsEqualTo("Smith");
            await Assert.That(stored.MonthlyIncome).IsEqualTo(1500m);
        }
    }

    [Test]
    public async Task AddHouseholdMemberAsync_SameNameAsSomeoneInTheHousehold_ThrowsAndAddsNobody()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.HouseholdMemberScenario.WithHouseholdMember("partner", Username, userId =>
                new Domain.Household.HouseholdMember(userId, "Jane", "Doe", null)));

        HouseholdMemberService subject = BuildSubject();

        // Act
        NameTakenException? exception = await Assert.ThrowsAsync<NameTakenException>(() =>
            subject.AddHouseholdMemberAsync(
                new AddHouseholdMember { FirstName = "jane ", LastName = "DOE", MonthlyIncome = 0 },
                CancellationToken));

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(exception!.Message).IsEqualTo("You already have a person called jane DOE");
            await Assert.That(await context.HouseholdMembers.CountAsync(CancellationToken)).IsEqualTo(1);
        }
    }

    [Test]
    public async Task AddHouseholdMemberAsync_SameFirstNameOnly_IsAllowed()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.HouseholdMemberScenario.WithHouseholdMember("partner", Username, userId =>
                new Domain.Household.HouseholdMember(userId, "Jane", "Doe", null)));

        HouseholdMemberService subject = BuildSubject();

        // Act
        HouseholdMember added = await subject.AddHouseholdMemberAsync(
            new AddHouseholdMember { FirstName = "Jane", LastName = "Smith", MonthlyIncome = 0 }, CancellationToken);

        // Assert
        await Assert.That(added.LastName).IsEqualTo("Smith");
    }

    [Test]
    public async Task UpdateHouseholdMemberAsync_ToSomeoneElsesName_Throws()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.HouseholdMemberScenario.WithHouseholdMember("partner", Username, userId =>
                new Domain.Household.HouseholdMember(userId, "Jane", "Doe", null)))
            .Do(s => s.HouseholdMemberScenario.WithHouseholdMember("child", Username, userId =>
                new Domain.Household.HouseholdMember(userId, "Sam", "Doe", null)));

        HouseholdMemberService subject = BuildSubject();

        // Act & Assert
        await Assert.ThrowsAsync<NameTakenException>(() => subject.UpdateHouseholdMemberAsync(
            Scenario.HouseholdMemberMappings["child"],
            new UpdateHouseholdMember { FirstName = "Jane", LastName = "Doe", MonthlyIncome = 0 }, CancellationToken));
    }

    [Test]
    public async Task UpdateHouseholdMemberAsync_KeepingTheirOwnName_SavesTheIncome()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.HouseholdMemberScenario.WithHouseholdMember("partner", Username, userId =>
                new Domain.Household.HouseholdMember(userId, "Jane", "Doe", null)));

        HouseholdMemberService subject = BuildSubject();

        // Act
        HouseholdMember updated = await subject.UpdateHouseholdMemberAsync(Scenario.HouseholdMemberMappings["partner"],
            new UpdateHouseholdMember { FirstName = "Jane", LastName = "Doe", MonthlyIncome = 900 }, CancellationToken);

        // Assert
        await Assert.That(updated.MonthlyIncome).IsEqualTo(900m);
    }

    [Test]
    public async Task UpdateHouseholdMemberAsync_WhenOwnedByAnotherUser_Throws()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.HouseholdMemberScenario.WithHouseholdMember("theirs", OtherUsername));

        HouseholdMemberService subject = BuildSubject();

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            subject.UpdateHouseholdMemberAsync(Scenario.HouseholdMemberMappings["theirs"],
                new UpdateHouseholdMember { FirstName = "A", LastName = "B", MonthlyIncome = 0 }, CancellationToken));
    }

    [Test]
    public async Task DeleteHouseholdMemberAsync_WhenExists_RemovesMemberAndReturnsTrue()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.HouseholdMemberScenario.WithHouseholdMember("partner", Username));

        HouseholdMemberService subject = BuildSubject();

        // Act
        bool deleted = await subject.DeleteHouseholdMemberAsync(Scenario.HouseholdMemberMappings["partner"],
            CancellationToken);

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(deleted).IsTrue();
            await Assert.That(await context.HouseholdMembers.CountAsync(CancellationToken)).IsEqualTo(0);
        }
    }

    [Test]
    public async Task DeleteHouseholdMemberAsync_WhenNotFound_ReturnsFalse()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username));
        HouseholdMemberService subject = BuildSubject();

        // Act
        bool deleted = await subject.DeleteHouseholdMemberAsync(Guid.NewGuid(), CancellationToken);

        // Assert
        await Assert.That(deleted).IsFalse();
    }

    [Test]
    public async Task DeleteHouseholdMemberAsync_WhenOwnedByAnotherUser_ReturnsFalseAndKeepsMember()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.HouseholdMemberScenario.WithHouseholdMember("theirs", OtherUsername));

        HouseholdMemberService subject = BuildSubject();

        // Act
        bool deleted = await subject.DeleteHouseholdMemberAsync(Scenario.HouseholdMemberMappings["theirs"],
            CancellationToken);

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(deleted).IsFalse();
            await Assert.That(await context.HouseholdMembers.CountAsync(CancellationToken)).IsEqualTo(1);
        }
    }

    [Test]
    public async Task UpdateRecognitionAsync_SavesAndRecognisesTheirTransactionsStraightAway()
    {
        // Arrange
        await SeedAccountAsync()
            .Do(s => s.HouseholdMemberScenario.WithHouseholdMember("partner", Username))
            .Do(s => s.TransactionScenario.WithTransaction("by-name", "joint", Details("J Smith 01JAN26")))
            .Do(s => s.TransactionScenario.WithTransaction("by-account", "joint",
                Details("Bills", reference: "112233 12345678")))
            .Do(s => s.TransactionScenario.WithTransaction("shopping", "joint", Details("Tesco")));

        Guid partnerId = Scenario.HouseholdMemberMappings["partner"];
        HouseholdMemberService subject = BuildSubject();

        // Act
        HouseholdMemberRecognitionSaved saved = await subject.UpdateRecognitionAsync(partnerId,
            new UpdateHouseholdMemberRecognition
            {
                PayeeNames = [" J Smith "],
                LinkedAccounts = [new LinkedAccount { SortCode = "11-22-33", Number = "12345678" }]
            }, CancellationToken);

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        Domain.Household.HouseholdMember persisted = await context.HouseholdMembers.SingleAsync(CancellationToken);

        Dictionary<Guid, BankTransaction> transactions =
            await context.BankTransactions.ToDictionaryAsync(x => x.Id, CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(saved.RecognisedTransactions).IsEqualTo(2);
            await Assert.That(saved.Member.PayeeNames).IsEquivalentTo(["J Smith"]);
            await Assert.That(saved.Member.LinkedAccounts.Single().SortCode).IsEqualTo("112233");
            await Assert.That(persisted.PayeeNames).IsEquivalentTo(["J Smith"]);

            await Assert.That(transactions[Scenario.TransactionMappings["by-name"]].Transfer!.PartnerHouseholdMemberId)
                .IsEqualTo(partnerId);

            await Assert.That(transactions[Scenario.TransactionMappings["shopping"]].Transfer).IsNull();
        }
    }

    [Test]
    public async Task UpdateRecognitionAsync_WhenOwnedByAnotherUser_ThrowsAndChangesNothing()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.UserScenario.WithUser(OtherUsername))
            .Do(s => s.HouseholdMemberScenario.WithHouseholdMember("theirs", OtherUsername));

        HouseholdMemberService subject = BuildSubject();

        // Act
        await Assert.ThrowsAsync<InvalidOperationException>(() => subject.UpdateRecognitionAsync(
            Scenario.HouseholdMemberMappings["theirs"],
            new UpdateHouseholdMemberRecognition { PayeeNames = ["Someone"] }, CancellationToken));

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        await Assert.That((await context.HouseholdMembers.SingleAsync(CancellationToken)).PayeeNames).IsEmpty();
    }

    [Test]
    public async Task DeleteHouseholdMemberAsync_TheirTransactionsCountAgain()
    {
        // Arrange
        await SeedAccountAsync()
            .Do(s => s.HouseholdMemberScenario.WithHouseholdMember("partner", Username))
            .Do(s => s.HouseholdMemberScenario.WithPayeeName("partner", "J Smith"))
            .Do(s => s.TransactionScenario.WithTransaction("by-name", "joint", Details("J Smith")));

        HouseholdMemberService subject = BuildSubject();
        await BuildMatcher().MatchAsync(CancellationToken);

        // Act
        await subject.DeleteHouseholdMemberAsync(Scenario.HouseholdMemberMappings["partner"], CancellationToken);

        // Assert
        await using FinanceTrackerContext context = await DbContextFactory.CreateDbContextAsync(CancellationToken);
        await Assert.That((await context.BankTransactions.SingleAsync(CancellationToken)).Transfer).IsNull();
    }

    private Task<TestingScenario> SeedAccountAsync() =>
        Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("joint", "bank"));

    private static TransactionDetails Details(string description, string? reference = null) =>
        new TransactionDetailsFaker().Generate() with
        {
            Description = description,
            IsPending = false,
            LabelledAsTransfer = false,
            Metadata = new TransactionMetadata(reference, null, null, null, null)
        };

    private TransferMatchingService BuildMatcher() =>
        new(CurrentUserFor(Username), DbContextFactory, NullLogger<TransferMatchingService>.Instance,
            TimeProvider.System, TestMetrics.Unobserved);

    [Test]
    public async Task GetHouseholdMembersAsync_TheUserIsInIt_ComesFirst()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.HouseholdMemberScenario.WithHouseholdMember("aaron", Username,
                static userId => new Domain.Household.HouseholdMember(userId, "Aaron", "Example", 100m)))
            .Do(s => s.HouseholdMemberScenario.WithSelf("you", Username));

        // Act
        List<HouseholdMember> members = await BuildSubject().GetHouseholdMembersAsync(CancellationToken)
            .ToListAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(members[0].IsYou).IsTrue();
            await Assert.That(members[0].IncomeFollowsPay).IsTrue();
            await Assert.That(members[1].IsYou).IsFalse();
        }
    }

    [Test]
    public async Task DeleteHouseholdMemberAsync_TheUser_IsRefused()
    {
        // Arrange
        TestingScenario scenario = await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.HouseholdMemberScenario.WithSelf("you", Username));

        // Act and assert
        await Assert.ThrowsAsync<Domain.Common.DomainRuleException>(() =>
            BuildSubject().DeleteHouseholdMemberAsync(scenario.HouseholdMemberMappings["you"], CancellationToken));
    }

    [Test]
    public async Task UpdateHouseholdMemberAsync_TheUser_IsRefused()
    {
        // Arrange
        TestingScenario scenario = await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.HouseholdMemberScenario.WithSelf("you", Username));

        // Act and assert
        await Assert.ThrowsAsync<Domain.Common.DomainRuleException>(() => BuildSubject().UpdateHouseholdMemberAsync(
            scenario.HouseholdMemberMappings["you"],
            new UpdateHouseholdMember { FirstName = "Someone", LastName = "Else", MonthlyIncome = 1 },
            CancellationToken));
    }

    [Test]
    public async Task UpdateOwnIncomeAsync_GivenAnAmount_StopsFollowingPay()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.HouseholdMemberScenario.WithSelf("you", Username));

        // Act
        HouseholdMember saved = await BuildSubject().UpdateOwnIncomeAsync(
            new UpdateOwnIncome { FollowsPay = false, MonthlyIncome = 3100m }, CancellationToken);

        // Assert
        await Assert.That((saved.IncomeFollowsPay, saved.MonthlyIncome)).IsEqualTo((false, (decimal?)3100m));
    }

    [Test]
    public async Task UpdateOwnIncomeAsync_BackToFollowingPay_TakesThePayAlreadyFound()
    {
        // Arrange
        await Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("current", "bank"))
            .Do(s => s.PayScenario.WithPayOnTheLastWorkingDay(Username, "current", new DateOnly(2025, 6, 30)))
            .Do(s => s.HouseholdMemberScenario.WithSelf("you", Username, ownIncome: 3100m));

        // Act
        HouseholdMember saved = await BuildSubject().UpdateOwnIncomeAsync(
            new UpdateOwnIncome { FollowsPay = true, MonthlyIncome = 0 }, CancellationToken);

        // Assert
        await Assert.That((saved.IncomeFollowsPay, saved.MonthlyIncome)).IsEqualTo((true, (decimal?)2400m));
    }

    [Test]
    public async Task GetHouseholdIncomeAsync_NothingKnown_IsNotKnown()
    {
        // Arrange
        await SeedIncomeAsync();
        SeeAccounts(shareThePartners: false);

        // Act
        HouseholdIncome income = await BuildSubject(_accountScope).GetHouseholdIncomeAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(income.IsKnown).IsFalse();
            await Assert.That(income.Monthly).IsEqualTo(0m);
            await Assert.That(income.People.Single().Source).IsEqualTo(IncomeSource.None);
        }
    }

    [Test]
    public async Task GetHouseholdIncomeAsync_TheirPayAndAMembersEnteredIncome_AreAddedUp()
    {
        // Arrange
        await SeedIncomeAsync()
            .Do(s => s.PayScenario.WithPayOnTheLastWorkingDay(Username, "current", new DateOnly(2025, 6, 30)))
            .Do(s => s.HouseholdMemberScenario.WithHouseholdMember("lodger", Username,
                static userId => new Domain.Household.HouseholdMember(userId, "Alex", "Example", 800m)));

        SeeAccounts(shareThePartners: false);

        // Act
        HouseholdIncome income = await BuildSubject(_accountScope).GetHouseholdIncomeAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(income.IsKnown).IsTrue();
            await Assert.That(income.Monthly).IsEqualTo(3200m);
            await Assert.That(income.People[0].IsYou).IsTrue();

            await Assert.That((income.People[0].Source, income.People[0].Monthly))
                .IsEqualTo((IncomeSource.Pay, 2400m));

            await Assert.That((income.People[1].Name, income.People[1].Source, income.People[1].Monthly))
                .IsEqualTo(("Alex Example", IncomeSource.Entered, 800m));
        }
    }

    [Test]
    [Arguments(null, IncomeSource.Pay, 2400)]
    [Arguments(3000d, IncomeSource.Entered, 3000)]
    public async Task GetHouseholdIncomeAsync_TheUserInTheirHousehold_IsTheirPayUnlessTheyGaveAnIncome(
        double? given, IncomeSource source, double monthly)
    {
        // Arrange
        await SeedIncomeAsync()
            .Do(s => s.PayScenario.WithPayOnTheLastWorkingDay(Username, "current", new DateOnly(2025, 6, 30)))
            .Do(s => s.HouseholdMemberScenario.WithSelf("you", Username, (decimal?)given));

        SeeAccounts(shareThePartners: false);

        // Act
        HouseholdIncome income = await BuildSubject(_accountScope).GetHouseholdIncomeAsync(CancellationToken);

        // Assert
        PersonIncome you = income.People.Single();

        using (Assert.Multiple())
        {
            await Assert.That(you.IsYou).IsTrue();
            await Assert.That(you.HouseholdMemberId).IsEqualTo(Scenario.HouseholdMemberMappings["you"]);
            await Assert.That((you.Source, you.Monthly)).IsEqualTo((source, (decimal)monthly));
        }
    }

    [Test]
    public async Task GetHouseholdIncomeAsync_LinkedPersonsPayAccountShared_IsTheirPay()
    {
        // Arrange
        await SeedPartnerAsync();
        SeeAccounts(shareThePartners: true);

        // Act
        HouseholdIncome income = await BuildSubject(_accountScope).GetHouseholdIncomeAsync(CancellationToken);

        // Assert
        PersonIncome partner = income.People.Single(static x => x.HouseholdMemberId is not null);
        await Assert.That((partner.Source, partner.Monthly)).IsEqualTo((IncomeSource.Pay, 2400m));
    }

    [Test]
    public async Task GetHouseholdIncomeAsync_LinkedPersonsPayAccountNotShared_IsWhatWasEntered()
    {
        // Arrange
        await SeedPartnerAsync();
        SeeAccounts(shareThePartners: false);

        // Act
        HouseholdIncome income = await BuildSubject(_accountScope).GetHouseholdIncomeAsync(CancellationToken);

        // Assert
        PersonIncome partner = income.People.Single(static x => x.HouseholdMemberId is not null);
        await Assert.That((partner.Source, partner.Monthly)).IsEqualTo((IncomeSource.Entered, 1000m));
    }

    [Test]
    public async Task GetHouseholdIncomeAsync_JustMe_IsOnlyTheirOwn()
    {
        // Arrange
        await SeedPartnerAsync()
            .Do(s => s.PayScenario.WithPayOnTheLastWorkingDay(Username, "current", new DateOnly(2025, 6, 30)));

        SeeAccounts(shareThePartners: true, justMe: true);

        // Act
        HouseholdIncome income = await BuildSubject(_accountScope).GetHouseholdIncomeAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(income.IsJustYou).IsTrue();
            await Assert.That(income.People.Select(static x => x.IsYou)).IsEquivalentTo([true]);
            await Assert.That(income.Monthly).IsEqualTo(2400m);
        }
    }

    /// <summary>
    /// The user with a current account, for household income.
    /// </summary>
    private Task<TestingScenario> SeedIncomeAsync() =>
        Scenario.Do(s => s.UserScenario.WithUser(Username))
            .Do(s => s.BankConnectionScenario.WithConnection("bank", Username))
            .Do(s => s.BankAccountScenario.WithAccount("current", "bank", static (userId, connectionId) =>
                new BankAccount(userId, connectionId, "current-1", "TRANSACTION", "Current", "GBP")));

    /// <summary>
    /// The user with a household member linked to another user, who has their own pay and 1000 a month entered.
    /// </summary>
    private Task<TestingScenario> SeedPartnerAsync() =>
        SeedIncomeAsync()
            .Do(s => s.UserScenario.WithUser(PartnerUsername))
            .Do(s => s.BankConnectionScenario.WithConnection("partner-bank", PartnerUsername))
            .Do(s => s.BankAccountScenario.WithAccount("partner-current", "partner-bank",
                static (userId, connectionId) =>
                    new BankAccount(userId, connectionId, "partner-current-1", "TRANSACTION", "Current", "GBP")))
            .Do(s => s.PayScenario.WithPayOnTheLastWorkingDay(PartnerUsername, "partner-current",
                new DateOnly(2025, 6, 30)))
            .Do(s => s.HouseholdMemberScenario.WithHouseholdMember("partner", Username, userId =>
            {
                Domain.Household.HouseholdMember member = new(userId, "Sam", "Example", 1000m);
                member.LinkToUser(Scenario.UserMappings[PartnerUsername], "Sam", "Example");
                return member;
            }));

    /// <summary>
    /// The accounts the user can see, their own and, when <paramref name="shareThePartners"/>, the partner's.
    /// </summary>
    /// <param name="shareThePartners">Whether the partner shares their current account.</param>
    /// <param name="justMe">Whether the user chose Just me, which leaves the partner's out of their view.</param>
    private void SeeAccounts(bool shareThePartners, bool justMe = false)
    {
        Dictionary<Guid, Guid> shared = [];

        if (shareThePartners)
        {
            shared[Scenario.AccountMappings["partner-current"]] = Scenario.UserMappings[PartnerUsername];
        }

        AccountsInView view = new(Scenario.UserMappings[Username],
            new HashSet<Guid> { Scenario.AccountMappings["current"] }, shared, new HashSet<Guid>(),
            new HashSet<Guid>(), new HashSet<Guid>(), new Dictionary<Guid, Guid>());

        _accountScope.ResolveAllAsync(Arg.Any<FinanceTrackerContext>(), Arg.Any<CancellationToken>())
            .Returns(view);

        AccountsInView inView = view;

        if (justMe)
        {
            inView = view with { SharedOwners = new Dictionary<Guid, Guid>(), IsJustMe = true };
        }

        _accountScope.ResolveAsync(Arg.Any<FinanceTrackerContext>(), Arg.Any<CancellationToken>())
            .Returns(inView);
    }

    /// <param name="accountScope">Which accounts the user can see, the real scope when omitted.</param>
    private HouseholdMemberService BuildSubject(IAccountScope? accountScope = null) =>
        new(CurrentUserFor(Username), DbContextFactory, NullLogger<HouseholdMemberService>.Instance, BuildMatcher(),
            accountScope ?? new AccountScope(CurrentUserFor(Username)));
}
