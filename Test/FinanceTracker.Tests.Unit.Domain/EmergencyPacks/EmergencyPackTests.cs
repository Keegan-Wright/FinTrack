using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.EmergencyPacks;

namespace FinanceTracker.Tests.Unit.Domain.EmergencyPacks;

[Category("Domain")]
public class EmergencyPackTests
{
    private static readonly Guid UserId = Guid.NewGuid();

    [Test]
    public async Task Constructor_IsEmpty_AndNeverReminds()
    {
        // Act
        EmergencyPack pack = new(UserId);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(pack.Notes).IsNull();
            await Assert.That(pack.Contacts).IsEmpty();
            await Assert.That(pack.RemindOn).IsNull();
            await Assert.That(pack.IsReminderDue(new DateOnly(2030, 1, 1))).IsFalse();
        }
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("   ")]
    public async Task ChangeNotes_Blank_IsNone(string? notes)
    {
        // Arrange
        EmergencyPack pack = new(UserId);
        pack.ChangeNotes("The will is with the solicitor");

        // Act
        pack.ChangeNotes(notes);

        // Assert
        await Assert.That(pack.Notes).IsNull();
    }

    [Test]
    public async Task ChangeNotes_TrimsThem()
    {
        // Arrange
        EmergencyPack pack = new(UserId);

        // Act
        pack.ChangeNotes("  The will is with the solicitor  ");

        // Assert
        await Assert.That(pack.Notes).IsEqualTo("The will is with the solicitor");
    }

    [Test]
    public async Task ReplaceContacts_KeepsTheirOrder_TrimmedWithBlanksAsNone()
    {
        // Arrange
        EmergencyPack pack = new(UserId);
        pack.ReplaceContacts([new PackContact("Old", null, null, null)]);

        // Act
        pack.ReplaceContacts(
        [
            new PackContact("  Jane Doe ", " Solicitor ", "01234 567890", "  "),
            new PackContact("Sam Smith", null, null, "sam@example.test")
        ]);

        // Assert
        await Assert.That(pack.Contacts).IsEquivalentTo([
            new PackContact("Jane Doe", "Solicitor", "01234 567890", null),
            new PackContact("Sam Smith", null, null, "sam@example.test")
        ]);
    }

    [Test]
    public async Task ReplaceContacts_NoName_Throws()
    {
        // Arrange
        EmergencyPack pack = new(UserId);

        // Act and assert
        await Assert.That(() => pack.ReplaceContacts([new PackContact(" ", "Executor", null, null)]))
            .Throws<ArgumentException>();
    }

    [Test]
    public async Task ReplaceContacts_TooMany_Throws()
    {
        // Arrange
        EmergencyPack pack = new(UserId);

        IEnumerable<PackContact> contacts = Enumerable.Range(0, EmergencyPack.MaxContacts + 1)
            .Select(static x => new PackContact($"Person {x}", null, null, null));

        // Act and assert
        await Assert.That(() => pack.ReplaceContacts(contacts)).Throws<DomainRuleException>();
    }

    [Test]
    public async Task Made_RemindsSixMonthsLater()
    {
        // Arrange
        EmergencyPack pack = new(UserId);

        // Act
        pack.Made(new DateOnly(2026, 12, 21));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(pack.RemindOn).IsEqualTo(new DateOnly(2027, 6, 21));
            await Assert.That(pack.IsReminderDue(new DateOnly(2027, 6, 20))).IsFalse();
            await Assert.That(pack.IsReminderDue(new DateOnly(2027, 6, 21))).IsTrue();
        }
    }
}
