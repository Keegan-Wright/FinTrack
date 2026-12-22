using Bunit;
using FinanceTracker.Client.Components.Transactions;
using FinanceTracker.Contracts.Documents;
using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Tests.Unit.Client.Transactions;

public class TransactionChipsTests : ComponentTestBase
{
    private static readonly Guid LoanId = Guid.NewGuid();

    [Test]
    public async Task For_PutsWhatItPaysFirstThenTagsThenTheBanks()
    {
        // Act
        IReadOnlyList<TransactionChip> chips = TransactionChips.For(Linked());

        // Assert
        await Assert.That(chips.Select(static x => (x.Text, x.Kind))).IsEquivalentTo(
            [
                ("Streaming", TransactionChipKind.Link), ("Car loan", TransactionChipKind.Link),
                ("Holiday", TransactionChipKind.Link), ("Treats", TransactionChipKind.Tag),
                ("Groceries", TransactionChipKind.Tag), ("Shopping", TransactionChipKind.Bank)
            ],
            TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task For_LinksEachToItsPageAndSaysWhy()
    {
        // Act
        Dictionary<string, TransactionChip> chips = TransactionChips.For(Linked()).ToDictionary(static x => x.Text);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(chips["Streaming"].Href).IsEqualTo("Bills");

            await Assert.That(chips["Streaming"].Title)
                .IsEqualTo("Pays your subscription Streaming, by your rule Streaming Co");

            await Assert.That(chips["Car loan"].Href).IsEqualTo($"Debts/{LoanId}");
            await Assert.That(chips["Car loan"].Title).IsEqualTo("Pays off Car loan, chosen by you");
            await Assert.That(chips["Holiday"].Href).IsEqualTo("SavingsGoals");
            await Assert.That(chips["Groceries"].Title).IsEqualTo("From your rule Weekly shop");
            await Assert.That(chips["Treats"].Title).IsNull();
        }
    }

    [Test]
    [Arguments("Sam Example", "Belongs to Sam Example")]
    [Arguments("You", "Belongs to you")]
    public async Task For_BelongsToSomeone_SaysWhoEvenOnThePhoneList(string belongsTo, string title)
    {
        // Arrange
        Transaction transaction = TransactionListTests.Transaction("PHONE CO", -20m, belongsTo: belongsTo);

        // Act
        TransactionChip chip = TransactionChips.For(transaction, linksOnly: true).Single();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(chip.Text).IsEqualTo(belongsTo);
            await Assert.That(chip.Title).IsEqualTo(title);
        }
    }

    [Test]
    public async Task For_ABillThatIsntASubscription_ReadsAsABill()
    {
        // Arrange
        Transaction rent = TransactionListTests.Transaction("RENT", -650m, bill: new TransactionBill
        {
            BillId = Guid.NewGuid(), BillName = "Rent", DecidedBy = TransferDecidedBy.FinTrack
        });

        // Act
        TransactionChip chip = TransactionChips.For(rent).Single();

        // Assert
        await Assert.That(chip.Title).IsEqualTo("Pays Rent, matched by FinTrack");
    }

    [Test]
    public async Task For_AnotherPersonsBillAndDebt_NamesThemWithoutALinkAndSaysWhoseTheyAre()
    {
        // Arrange
        Transaction shared = TransactionListTests.Transaction("RENT", -650m, sharedBy: "Sam Taylor",
            bill: new TransactionBill
            {
                BillId = Guid.NewGuid(), BillName = "Rent", IsSubscription = true, DecidedBy = TransferDecidedBy.Rule,
                RuleName = "Landlord", OwnerName = "Sam Taylor"
            },
            debt: new TransactionDebt
            {
                DebtId = Guid.NewGuid(), DebtName = "Loan", DecidedBy = TransferDecidedBy.User,
                OwnerName = "Sam Taylor"
            });

        // Act
        Dictionary<string, TransactionChip> chips = TransactionChips.For(shared).ToDictionary(static x => x.Text);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(chips["Rent"].Href).IsNull();

            await Assert.That(chips["Rent"].Title)
                .IsEqualTo("Pays Sam Taylor's subscription Rent, by Sam Taylor's rule Landlord");

            await Assert.That(chips["Loan"].Href).IsNull();
            await Assert.That(chips["Loan"].Title).IsEqualTo("Pays off Loan, chosen by Sam Taylor");
        }
    }

    [Test]
    [Arguments(-900, null, "Assets/", "Paid into Pension, chosen by you")]
    [Arguments(500, "Sam Taylor", null, "Taken out of Pension, chosen by Sam Taylor")]
    public async Task For_AnAsset_SaysWhichWayAndLinksOnlyToTheirOwn(int amount, string? owner, string? href,
        string title)
    {
        // Arrange
        Guid assetId = Guid.NewGuid();

        Transaction transaction = TransactionListTests.Transaction("PENSION CO", amount,
            asset: new TransactionAsset
            {
                AssetId = assetId, AssetName = "Pension", DecidedBy = TransferDecidedBy.User, OwnerName = owner
            });

        // Act
        TransactionChip chip = TransactionChips.For(transaction).Single(static x => x.Text == "Pension");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(chip.Href).IsEqualTo(href is null ? null : href + assetId);
            await Assert.That(chip.Title).IsEqualTo(title);
        }
    }

    [Test]
    public async Task For_SaidToPayNoBillOrDebt_HasNoChipForThem()
    {
        // Arrange
        Transaction transaction = TransactionListTests.Transaction("SHOP", -5m,
            bill: new TransactionBill { DecidedBy = TransferDecidedBy.User },
            debt: new TransactionDebt { DecidedBy = TransferDecidedBy.User });

        // Act & Assert
        await Assert.That(TransactionChips.For(transaction)).IsEmpty();
    }

    [Test]
    public async Task For_LinksOnly_LeavesOutTheTags()
    {
        // Act
        IReadOnlyList<TransactionChip> chips = TransactionChips.For(Linked(), linksOnly: true);

        // Assert
        await Assert.That(chips.Select(static x => x.Text)).IsEquivalentTo(["Streaming", "Car loan", "Holiday"],
            TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task Render_LinksAreAnchorsToTheirPages()
    {
        // Act
        IRenderedComponent<TransactionChipList> cut = Render<TransactionChipList>(p => p
            .Add(x => x.Transaction, Linked()));

        // Assert
        await Assert.That(cut.FindAll("a").Select(static x => x.GetAttribute("href") ?? string.Empty))
            .IsEquivalentTo(["Bills", $"Debts/{LoanId}", "SavingsGoals"]);
    }

    [Test]
    public async Task Render_NothingToShow_RendersNothing() =>
        await Assert.That(Render<TransactionChipList>(p => p
                .Add(x => x.Transaction, TransactionListTests.Transaction("SHOP", -5m)))
            .Markup.Trim()).IsEmpty();

    private static Transaction Linked()
    {
        Transaction transaction = TransactionListTests.Transaction("STREAMCO", -9.99m,
            bill: new TransactionBill
            {
                BillId = Guid.NewGuid(), BillName = "Streaming", IsSubscription = true,
                DecidedBy = TransferDecidedBy.Rule, RuleName = "Streaming Co"
            },
            debt: new TransactionDebt { DebtId = LoanId, DebtName = "Car loan", DecidedBy = TransferDecidedBy.User });

        return new Transaction
        {
            TransactionId = transaction.TransactionId,
            Description = transaction.Description,
            TransactionType = transaction.TransactionType,
            TransactionCategory = transaction.TransactionCategory,
            Amount = transaction.Amount,
            Currency = transaction.Currency,
            TransactionTime = transaction.TransactionTime,
            Pending = false,
            Tags = ["Shopping", "Treats", "Groceries"],
            Bill = transaction.Bill,
            Debt = transaction.Debt,
            SavingsGoals = [new TransactionSavingsGoal { SavingsGoalId = Guid.NewGuid(), Name = "Holiday" }],
            CustomTags = ["Treats", "Groceries"],
            BankClassifications = ["Shopping"],
            TagsFromRules =
            [
                new TransactionRuleTag { Tag = "Groceries", RuleId = Guid.NewGuid(), RuleName = "Weekly shop" }
            ]
        };
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task For_Split_SaysHowManyWaysAndListsThePartsInItsTooltip(bool linksOnly)
    {
        // Arrange
        using CultureScope culture = new();

        Transaction transaction = TransactionListTests.Transaction("Supermarket", -100m, splits:
        [
            new TransactionSplitPart { Amount = -60m, Tag = "Groceries" },
            new TransactionSplitPart { Amount = -40m }
        ]);

        // Act
        TransactionChip chip = TransactionChips.For(transaction, linksOnly).Single();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(chip.Text).IsEqualTo("Split 2 ways");
            await Assert.That(chip.Title).IsEqualTo("Split into £60.00 Groceries, £40.00 untagged");
        }
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task For_ReturnAndWarrantyDates_AreShownOnThePhoneListToo(bool linksOnly)
    {
        // Arrange
        using CultureScope culture = new();

        Transaction transaction = TransactionListTests.Transaction("ELECTRICALS", -49.99m,
            returnBy: new DateOnly(2026, 11, 3), warrantyUntil: new DateOnly(2028, 10, 4));

        // Act
        IReadOnlyList<TransactionChip> chips = TransactionChips.For(transaction, linksOnly);

        // Assert
        await Assert.That(chips.Select(static x => (x.Text, x.Title ?? string.Empty))).IsEquivalentTo(
            [
                ("Return by 3 Nov 2026", "The last day to return it is 3 November 2026"),
                ("Warranty to 4 Oct 2028", "Under warranty until 4 October 2028")
            ],
            TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task For_Documents_SaysWhatTheyAreOnThePhoneListToo(bool linksOnly)
    {
        // Arrange
        Transaction transaction = TransactionListTests.Transaction("ELECTRICALS", -49.99m,
            documentKinds: [DocumentKind.Warranty, DocumentKind.Receipt, DocumentKind.Warranty]);

        // Act
        IReadOnlyList<TransactionChip> chips = TransactionChips.For(transaction, linksOnly);

        // Assert
        await Assert.That(chips.Select(static x => x.Text)).IsEquivalentTo(["Receipt, warranty"]);
    }
}
