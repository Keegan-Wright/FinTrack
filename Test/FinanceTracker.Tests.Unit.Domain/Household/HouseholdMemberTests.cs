using FinanceTracker.Domain.Household;
using FinanceTracker.Domain.OpenBanking.Accounts;

namespace FinanceTracker.Tests.Unit.Domain.Household;

[Category("Domain")]
public class HouseholdMemberTests
{
    [Test]
    [Arguments("", "User", 100)]
    [Arguments("Test", "", 100)]
    [Arguments("Test", "User", -1)]
    public void HouseholdMember_InvalidConstruction_Throws_ArgumentException(string firstName, string lastName,
        decimal income)
    {
        Assert.Throws<ArgumentException>(() =>
            _ = new HouseholdMember(Guid.NewGuid(), firstName, lastName, income));
    }

    [Test]
    [Arguments("Test", "")]
    [Arguments("", "User")]
    public void HouseholdMember_Rename_EmptyString_Throws_ArgumentException(string firstName, string lastName)
    {
        var householdMember = new HouseholdMember(Guid.NewGuid(), "Test", "User", 100m);

        Assert.Throws<ArgumentException>(() =>
            householdMember.Rename(firstName, lastName));
    }

    [Test]
    public async Task HouseholdMember_Rename_ValidString_DoesNotThrow()
    {
        var householdMember = new HouseholdMember(Guid.NewGuid(), "Test", "User", 100m);

        string newFirstName = "UpdatedFirstName";
        string newLastName = "UpdatedLastName";

        householdMember.Rename(newFirstName, newLastName);

        using (Assert.Multiple())
        {
            await Assert.That(householdMember.FirstName).IsEqualTo(newFirstName);
            await Assert.That(householdMember.LastName).IsEqualTo(newLastName);
        }
    }


    [Test]
    public void HouseholdMember_ChangeMonthlyIncome_InvalidDecimal_Throws_ArgumentException()
    {
        var householdMember = new HouseholdMember(Guid.NewGuid(), "Test", "User", 100m);

        Assert.Throws<ArgumentException>(() =>
            householdMember.ChangeMonthlyIncome(-1m));
    }

    [Test]
    public async Task HouseholdMember_ChangeMonthlyIncome_ValidDecimal_DoesNotThrow()
    {
        var householdMember = new HouseholdMember(Guid.NewGuid(), "Test", "User", 100m);

        decimal newIncome = 500m;

        householdMember.ChangeMonthlyIncome(newIncome);

        await Assert.That(householdMember.MonthlyIncome).IsEqualTo(newIncome);
    }

    [Test]
    public async Task HouseholdMember_ValidConstruction_SetsProperties()
    {
        var userId = Guid.NewGuid();

        var householdMember = new HouseholdMember(userId, "Jane", "Doe", 1500m);

        using (Assert.Multiple())
        {
            await Assert.That(householdMember.UserId).IsEqualTo(userId);
            await Assert.That(householdMember.FirstName).IsEqualTo("Jane");
            await Assert.That(householdMember.LastName).IsEqualTo("Doe");
            await Assert.That(householdMember.MonthlyIncome).IsEqualTo(1500m);
        }
    }

    [Test]
    public async Task HouseholdMember_NullIncome_IsValid()
    {
        var householdMember = new HouseholdMember(Guid.NewGuid(), "Test", "User", null);

        await Assert.That(householdMember.MonthlyIncome).IsNull();
    }

    [Test]
    public async Task HouseholdMember_ChangeMonthlyIncome_Null_ClearsIncome()
    {
        var householdMember = new HouseholdMember(Guid.NewGuid(), "Test", "User", 100m);

        householdMember.ChangeMonthlyIncome(null);

        await Assert.That(householdMember.MonthlyIncome).IsNull();
    }

    [Test]
    public async Task HouseholdMember_ChangeMonthlyIncome_Zero_IsValid()
    {
        var householdMember = new HouseholdMember(Guid.NewGuid(), "Test", "User", 100m);

        householdMember.ChangeMonthlyIncome(0m);

        await Assert.That(householdMember.MonthlyIncome).IsEqualTo(0m);
    }

    [Test]
    [Arguments(null, "User")]
    [Arguments("Test", null)]
    [Arguments(" ", "User")]
    [Arguments("Test", " ")]
    public void HouseholdMember_Rename_NullOrWhitespace_Throws_ArgumentException(string? firstName, string? lastName)
    {
        var householdMember = new HouseholdMember(Guid.NewGuid(), "Test", "User", 100m);

        Assert.Throws<ArgumentException>(() =>
            householdMember.Rename(firstName!, lastName!));
    }

    [Test]
    public async Task HouseholdMember_Rename_Invalid_KeepsExistingName()
    {
        var householdMember = new HouseholdMember(Guid.NewGuid(), "Test", "User", 100m);

        Assert.Throws<ArgumentException>(() =>
            householdMember.Rename("Updated", ""));

        await Assert.That(householdMember.FirstName).IsEqualTo("Test");
    }

    [Test]
    public async Task HouseholdMember_AddPayeeName_TrimsAndIgnoresDuplicatesInAnyCase()
    {
        var householdMember = new HouseholdMember(Guid.NewGuid(), "Test", "User", 100m);

        householdMember.AddPayeeName("  J Smith ");
        householdMember.AddPayeeName("J Smith");

        await Assert.That(householdMember.PayeeNames).IsEquivalentTo(["J Smith"]);
    }

    [Test]
    public async Task HouseholdMember_ReplaceRecognition_ReplacesNamesAndAccounts()
    {
        var householdMember = new HouseholdMember(Guid.NewGuid(), "Test", "User", 100m);
        householdMember.AddPayeeName("Old Name");
        householdMember.LinkAccount(AccountIdentifier.Create("112233", "12345678", null)!);
        AccountIdentifier replacement = AccountIdentifier.Create("220040", "20589674", null)!;

        householdMember.ReplaceRecognition(["J Smith", "J Smith", "Jane Smith"], [replacement, replacement]);

        using (Assert.Multiple())
        {
            await Assert.That(householdMember.PayeeNames).IsEquivalentTo(["J Smith", "Jane Smith"]);
            await Assert.That(householdMember.LinkedAccounts).IsEquivalentTo([replacement]);
        }
    }

    [Test]
    public async Task HouseholdMember_ReplaceRecognition_BlankName_ThrowsAndKeepsWhatWasThere()
    {
        var householdMember = new HouseholdMember(Guid.NewGuid(), "Test", "User", 100m);
        householdMember.AddPayeeName("J Smith");

        Assert.Throws<ArgumentException>(() => householdMember.ReplaceRecognition(["Jane", " "], []));

        await Assert.That(householdMember.PayeeNames).IsEquivalentTo(["J Smith"]);
    }

    [Test]
    public async Task HouseholdMember_LinkAccount_IgnoresAnAlreadyLinkedAccount()
    {
        var householdMember = new HouseholdMember(Guid.NewGuid(), "Test", "User", 100m);

        householdMember.LinkAccount(AccountIdentifier.Create("11-22-33", "12345678", null)!);
        householdMember.LinkAccount(AccountIdentifier.Create("112233", "12345678", null)!);

        await Assert.That(householdMember.LinkedAccounts).Count().IsEqualTo(1);
    }

    [Test]
    [Arguments("Jane Smith", null, true)]
    [Arguments("JANE SMITH", null, true)]
    [Arguments("  J Smith 01JAN26", null, true)]
    [Arguments("J Smith-Jones", null, true)]
    [Arguments("J SMITHSON LTD", null, false)]
    [Arguments("Tesco", null, false)]
    [Arguments(null, null, false)]
    [Arguments("J Smith", "112233 12345678", true)]
    [Arguments("Bills", "112233 12345678 01JAN26", true)]
    [Arguments("Bills", "112233 99999999", false)]
    public async Task HouseholdMember_Recognises_ByPayeeNameOrLinkedAccount(string? description, string? reference,
        bool recognised)
    {
        var householdMember = new HouseholdMember(Guid.NewGuid(), "Jane", "Smith", null);
        householdMember.AddPayeeName("Jane Smith");
        householdMember.AddPayeeName("J Smith");
        householdMember.LinkAccount(AccountIdentifier.Create("112233", "12345678", null)!);

        await Assert.That(householdMember.Recognises(description, reference)).IsEqualTo(recognised);
    }

    [Test]
    [Arguments("112233 87654321", true)]
    [Arguments("112233 99999999", false)]
    public async Task HouseholdMember_Recognises_TheirOwnAccountsWhenGiven(string reference, bool recognised)
    {
        var householdMember = new HouseholdMember(Guid.NewGuid(), "Sam", "Taylor", null);

        bool result = householdMember.Recognises("Bills", reference,
            [AccountIdentifier.Create("112233", "87654321", null)!]);

        await Assert.That(result).IsEqualTo(recognised);
    }

    [Test]
    public async Task ForSelf_NoLastName_IsTheOwnerFollowingPay()
    {
        // Act
        HouseholdMember self = HouseholdMember.ForSelf(Guid.NewGuid(), "Alex", string.Empty);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(self.IsSelf).IsTrue();
            await Assert.That(self.IncomeFollowsPay).IsTrue();
            await Assert.That((self.FirstName, self.LastName)).IsEqualTo(("Alex", string.Empty));
            await Assert.That(self.MonthlyIncome).IsNull();
        }
    }

    [Test]
    public async Task FollowPay_WhileItFollowsPay_FillsTheIncome()
    {
        // Arrange
        HouseholdMember self = HouseholdMember.ForSelf(Guid.NewGuid(), "Alex", "Example");

        // Act
        bool changed = self.FollowPay(2400m);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(changed).IsTrue();
            await Assert.That(self.MonthlyIncome).IsEqualTo(2400m);
        }
    }

    [Test]
    public async Task FollowPay_OwnerGaveAnIncome_KeepsIt()
    {
        // Arrange
        HouseholdMember self = HouseholdMember.ForSelf(Guid.NewGuid(), "Alex", "Example");
        self.ChooseOwnIncome(3000m, followsPay: false);

        // Act
        bool changed = self.FollowPay(2400m);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(changed).IsFalse();
            await Assert.That(self.MonthlyIncome).IsEqualTo(3000m);
        }
    }

    [Test]
    public async Task FollowPay_SomeoneElse_LeavesTheirIncome()
    {
        // Arrange
        HouseholdMember member = new(Guid.NewGuid(), "Sam", "Example", 1000m);

        // Act
        bool changed = member.FollowPay(2400m);

        // Assert
        await Assert.That((changed, member.MonthlyIncome)).IsEqualTo((false, (decimal?)1000m));
    }

    [Test]
    [Arguments(null, true)]
    [Arguments(0d, true)]
    [Arguments(1500d, false)]
    public async Task BecomeSelf_FollowsPayOnlyWithoutAnIncome(double? income, bool followsPay)
    {
        // Arrange
        HouseholdMember member = new(Guid.NewGuid(), "Alex", "Example", (decimal?)income);

        // Act
        member.BecomeSelf("Alex", "Example");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(member.IsSelf).IsTrue();
            await Assert.That(member.IncomeFollowsPay).IsEqualTo(followsPay);
        }
    }

    [Test]
    public void BecomeSelf_LinkedToSomeoneElse_Throws()
    {
        HouseholdMember member = new(Guid.NewGuid(), "Sam", "Example", null);
        member.LinkToUser(Guid.NewGuid(), "Sam", "Example");

        Assert.Throws<InvalidOperationException>(() => member.BecomeSelf("Sam", "Example"));
    }

    [Test]
    public void LinkToUser_TheOwnersOwnMember_Throws()
    {
        HouseholdMember self = HouseholdMember.ForSelf(Guid.NewGuid(), "Alex", "Example");

        Assert.Throws<InvalidOperationException>(() => self.LinkToUser(Guid.NewGuid(), "Sam", "Example"));
    }

    [Test]
    public void ChooseOwnIncome_SomeoneElse_Throws()
    {
        HouseholdMember member = new(Guid.NewGuid(), "Sam", "Example", 1000m);

        Assert.Throws<InvalidOperationException>(() => member.ChooseOwnIncome(500m, followsPay: false));
    }
}
